using System.Buffers;
using System.Net.WebSockets;
using System.Text.Json;
using GameBox.Server.Rooms;
using Microsoft.Extensions.Options;

namespace GameBox.Server.Gateway;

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
    ILogger<WebSocketGateway> logger)
{
    public async Task HandleAsync(HttpContext http)
    {
        if (!http.WebSockets.IsWebSocketRequest)
        {
            http.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }
        if (!origins.IsAllowed(http.Request.Headers.Origin))
        {
            logger.LogWarning("WebSocket с недопустимого Origin {Origin}", http.Request.Headers.Origin.ToString());
            http.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
        var ticket = tickets.Validate(http.Request.Query["ticket"]);
        var room = ticket is null ? null : rooms.Find(ticket.RoomCode);
        if (ticket is null || room is null || !room.IsSeatOf(ticket.Seat, ticket.Player.PlayerId))
        {
            http.Response.StatusCode = ticket is null ? StatusCodes.Status401Unauthorized : StatusCodes.Status410Gone;
            return;
        }
        var ip = http.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        if (!limiter.TryAcquire(ip))
        {
            http.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            return;
        }

        try
        {
            using var socket = await http.WebSockets.AcceptWebSocketAsync();
            var connection = new ClientConnection(socket, ip, logger);
            var writer = connection.RunWriterAsync(lifetime.ApplicationStopping);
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
                    await connection.CloseAsync(WebSocketCloseStatus.MessageTooBig, "message_too_big");
                    return;
                }
                connection.Touch();
                if (!bucket.TryTake())
                {
                    connection.Send(Protocol.Encode("err", room.Code, new { code = Protocol.Errors.RateLimited }));
                    await connection.CloseAsync(WebSocketCloseStatus.PolicyViolation, Protocol.Errors.RateLimited);
                    return;
                }
                if (result.MessageType != WebSocketMessageType.Text) continue;
                Dispatch(connection, room, seat, buffer.AsSpan(0, length));
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (WebSocketException e)
        {
            logger.LogDebug(e, "Чтение из соединения {Id} прервано", connection.Id);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static void Dispatch(ClientConnection connection, Room room, int seat, ReadOnlySpan<byte> json)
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

    /// <summary>Простой «ведёрный» лимит частоты сообщений.</summary>
    private sealed class TokenBucket(int perSecond, int burst)
    {
        private double _tokens = burst;
        private long _last = Environment.TickCount64;

        public bool TryTake()
        {
            var now = Environment.TickCount64;
            _tokens = Math.Min(burst, _tokens + (now - _last) * perSecond / 1000.0);
            _last = now;
            if (_tokens < 1) return false;
            _tokens -= 1;
            return true;
        }
    }
}
