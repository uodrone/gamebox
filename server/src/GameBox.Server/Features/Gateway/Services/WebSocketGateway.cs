using System.Buffers;
using System.Net.WebSockets;
using System.Text.Json;
using GameBox.Server.Features.Rooms.Runtime;
using GameBox.Server.Features.Rooms.Services;
using GameBox.Server.Shared.Errors;
using GameBox.Server.Shared.Observability;
using GameBox.Server.Shared.Options;
using Microsoft.Extensions.Options;

namespace GameBox.Server.Features.Gateway.Services;

/// <summary>
/// Игровой трафик: клиент подключается к /ws?ticket=… Проверяются Origin, билет, лимиты соединений;
/// дальше сообщения читаются с ограничением размера и частоты и передаются в очередь комнаты.
/// ping обрабатывается прямо здесь (heartbeat работает и в лобби).
/// </summary>
public sealed class WebSocketGateway(
    RoomRegistry rooms,
    TicketService tickets,
    OriginPolicy origins,
    ConnectionLimiter limiter,
    IOptions<GameBoxOptions> options,
    IHostApplicationLifetime lifetime,
    GameBoxMetrics metrics,
    ILogger<WebSocketGateway> logger)
{
    public async Task HandleAsync(HttpContext http)
    {
        if (!http.WebSockets.IsWebSocketRequest)
        {
            metrics.ConnectionRejected("not_websocket");
            http.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }
        if (!origins.IsAllowed(http.Request.Headers.Origin))
        {
            logger.LogWarning("WebSocket с недопустимого Origin {Origin}", http.Request.Headers.Origin.ToString());
            metrics.ConnectionRejected("origin");
            http.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
        var ticket = tickets.Validate(http.Request.Query["ticket"]);
        var room = ticket is null ? null : rooms.Find(ticket.RoomCode);
        if (ticket is null || room is null || !room.IsSeatOf(ticket.Seat, ticket.Player.PlayerId))
        {
            metrics.ConnectionRejected(ticket is null ? "ticket" : "room_gone");
            http.Response.StatusCode = ticket is null ? StatusCodes.Status401Unauthorized : StatusCodes.Status410Gone;
            return;
        }
        var ip = http.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        if (!limiter.TryAcquire(ip))
        {
            metrics.ConnectionRejected("ip_limit");
            http.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            return;
        }

        try
        {
            using var socket = await http.WebSockets.AcceptWebSocketAsync();
            var connection = new ClientConnection(socket, ip, logger, metrics);
            var writer = connection.RunWriterAsync(lifetime.ApplicationStopping);
            metrics.ConnectionOpened();
            room.Post(new RoomCommand.Attach(ticket.Seat, connection));
            try
            {
                await ReadLoopAsync(connection, room, ticket.Seat);
            }
            finally
            {
                room.Post(new RoomCommand.Detach(connection));
                connection.Abort();
                await writer;
                metrics.ConnectionClosed();
            }
        }
        finally
        {
            limiter.Release(ip);
        }
    }

    private async Task ReadLoopAsync(ClientConnection connection, Room room, int seat)
    {
        var o = options.Value;
        var buffer = ArrayPool<byte>.Shared.Rent(o.MaxMessageBytes + 1);
        var bucket = new TokenBucket(o.MaxMessagesPerSecond, burst: o.MaxMessagesPerSecond);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(connection.Aborted, lifetime.ApplicationStopping);
        try
        {
            while (connection.Socket.State == WebSocketState.Open)
            {
                var length = 0;
                ValueWebSocketReceiveResult result;
                do
                {
                    if (length >= o.MaxMessageBytes)
                    {
                        metrics.ConnectionDropped("message_too_big");
                        await connection.CloseAsync(WebSocketCloseStatus.MessageTooBig, "message_too_big");
                        return;
                    }
                    result = await connection.Socket.ReceiveAsync(buffer.AsMemory(length, o.MaxMessageBytes + 1 - length), linked.Token);
                    length += result.Count;
                }
                while (!result.EndOfMessage && result.MessageType != WebSocketMessageType.Close);

                if (result.MessageType == WebSocketMessageType.Close)
                {
                    await connection.CloseAsync(WebSocketCloseStatus.NormalClosure, "bye");
                    return;
                }
                if (length > o.MaxMessageBytes)
                {
                    metrics.ConnectionDropped("message_too_big");
                    await connection.CloseAsync(WebSocketCloseStatus.MessageTooBig, "message_too_big");
                    return;
                }
                connection.Touch();
                metrics.BytesReceived(length);
                if (!bucket.TryTake())
                {
                    metrics.ConnectionDropped(ErrorCodes.RateLimited);
                    connection.Send(Protocol.Encode("err", room.Code, new { code = ErrorCodes.RateLimited }));
                    await connection.CloseAsync(WebSocketCloseStatus.PolicyViolation, ErrorCodes.RateLimited);
                    return;
                }
                if (result.MessageType != WebSocketMessageType.Text) continue;
                Dispatch(connection, room, seat, buffer.AsSpan(0, length), metrics);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception e) when (e is WebSocketException or IOException or ObjectDisposedException)
        {
            logger.LogDebug(e, "Чтение из соединения {Id} прервано", connection.Id);
            metrics.ConnectionDropped("io_error");
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static void Dispatch(ClientConnection connection, Room room, int seat, ReadOnlySpan<byte> json, GameBoxMetrics metrics)
    {
        JsonDocument doc;
        try
        {
            var reader = new Utf8JsonReader(json, new JsonReaderOptions { MaxDepth = 8 });
            doc = JsonDocument.ParseValue(ref reader);
        }
        catch (JsonException)
        {
            return;
        }
        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("t", out var t) || t.ValueKind != JsonValueKind.String) return;
            root.TryGetProperty("d", out var d);
            switch (t.GetString())
            {
                case "ping":
                    // клиент сообщает измеренный им RTT в следующем ping
                    if (d.ValueKind == JsonValueKind.Object && d.TryGetProperty("rtt", out var rtt) && rtt.TryGetDouble(out var ms)) metrics.ClientRtt(ms);
                    connection.Send(Protocol.Encode("pong", room.Code, d.ValueKind == JsonValueKind.Undefined ? null : d.Clone()));
                    break;
                case "ready":
                    room.Post(new RoomCommand.Ready(seat, connection, d.ValueKind != JsonValueKind.False));
                    break;
                case "in":
                    room.Post(new RoomCommand.Input(seat, connection, d.Clone()));
                    break;
                case "leave":
                    room.Post(new RoomCommand.Leave(seat, connection));
                    break;
            }
        }
    }
}
