using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text.Json;
using GameBox.Server.Features.Gateway.Services;
using MessagePack;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace GameBox.Server.Tests;

/// <summary>Сквозной сценарий через HTTP и WebSocket тестового сервера: приглашение, вход, готовность, матч, уход.</summary>
public sealed class DuelFlowTests(DuelFlowTests.Factory factory) : IClassFixture<DuelFlowTests.Factory>
{
    public sealed class Factory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("GameBox:TokenSecret", "test-secret-0123456789-0123456789-abcdef");
            builder.UseSetting("GameBox:StaticRoot", "");
        }
    }

    private sealed record Guest(string Token, string PlayerId, string Nick);
    private sealed record RoomTicket(string Code, string Ticket, int Seat);
    private sealed record Error(string Code, string Detail, int Status);

    private async Task<Guest> GuestAsync(HttpClient http)
    {
        var res = await http.PostAsJsonAsync("/api/v1/guest-sessions", new { nick = (string?)null });
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<Guest>())!;
    }

    private static HttpRequestMessage Authed(HttpMethod method, string url, string token, object? body = null)
    {
        var req = new HttpRequestMessage(method, url) { Content = body is null ? JsonContent.Create(new { }) : JsonContent.Create(body) };
        req.Headers.Authorization = new("Bearer", token);
        return req;
    }

    internal sealed class Ws(WebSocket socket) : IAsyncDisposable
    {
        private readonly List<JsonElement> _seen = [];

        /// <summary>Сообщение клиента в протоколе v2: MessagePack [тип, данные] в бинарном кадре.</summary>
        public async Task SendAsync(string t, object? d = null) =>
            await socket.SendAsync(Protocol.Encode(t, d), WebSocketMessageType.Binary, true, CancellationToken.None);

        public WebSocket Socket => socket;

        public async Task<JsonElement> WaitForAsync(Func<JsonElement, bool> match, int timeoutMs = 8000)
        {
            var existing = _seen.FirstOrDefault(match);
            if (existing.ValueKind != JsonValueKind.Undefined) return existing;
            using var cts = new CancellationTokenSource(timeoutMs);
            var buffer = new byte[64 * 1024];
            while (true)
            {
                var ms = new MemoryStream();
                WebSocketReceiveResult r;
                do
                {
                    r = await socket.ReceiveAsync(buffer, cts.Token);
                    ms.Write(buffer, 0, r.Count);
                }
                while (!r.EndOfMessage);
                if (r.MessageType == WebSocketMessageType.Close) throw new InvalidOperationException($"Сервер закрыл соединение: {socket.CloseStatusDescription}");
                Assert.Equal(WebSocketMessageType.Binary, r.MessageType);
                var msg = JsonDocument.Parse(MessagePackSerializer.ConvertToJson(ms.ToArray())).RootElement.Clone();
                _seen.Add(msg);
                if (match(msg)) return msg;
            }
        }

        /// <summary>Сообщение — массив [тип, данные].</summary>
        public static Func<JsonElement, bool> Type(string t) => m => m[0].GetString() == t;

        public static JsonElement Data(JsonElement m) => m[1];

        public ValueTask DisposeAsync()
        {
            socket.Abort();
            socket.Dispose();
            return ValueTask.CompletedTask;
        }
    }

    private async Task<Ws> ConnectAsync(string ticket, string version = "2")
    {
        var client = factory.Server.CreateWebSocketClient();
        client.ConfigureRequest = r => r.Headers.Origin = "http://localhost:5080";
        var socket = await client.ConnectAsync(new Uri(factory.Server.BaseAddress, $"ws?ticket={Uri.EscapeDataString(ticket)}&v={version}"), CancellationToken.None);
        return new Ws(socket);
    }

    [Fact]
    public async Task Дуэль_по_ссылке_от_создания_до_победы_по_неявке()
    {
        var http = factory.CreateClient();
        var a = await GuestAsync(http);
        var b = await GuestAsync(http);

        var created = await http.SendAsync(Authed(HttpMethod.Post, "/api/v1/rooms", a.Token, new { game = "snowcraft", mode = "duel" }));
        created.EnsureSuccessStatusCode();
        var room = (await created.Content.ReadFromJsonAsync<RoomTicket>())!;
        Assert.Equal(10, room.Code.Length);

        var joined = await http.SendAsync(Authed(HttpMethod.Post, $"/api/v1/rooms/{room.Code}/seats", b.Token));
        var join = (await joined.Content.ReadFromJsonAsync<RoomTicket>())!;
        Assert.Equal(1, join.Seat);

        var c = await GuestAsync(http);
        var third = await http.SendAsync(Authed(HttpMethod.Post, $"/api/v1/rooms/{room.Code}/seats", c.Token));
        Assert.Equal(HttpStatusCode.Conflict, third.StatusCode);
        Assert.Equal("room_full", (await third.Content.ReadFromJsonAsync<Error>())!.Code);

        await using var wa = await ConnectAsync(room.Ticket);
        await using var wb = await ConnectAsync(join.Ticket);
        var welcome = Ws.Data(await wa.WaitForAsync(Ws.Type("welcome")));
        Assert.Equal(room.Code, welcome.GetProperty("room").GetString());
        Assert.Equal(2, welcome.GetProperty("protocol").GetInt32());
        var hello = await wb.WaitForAsync(Ws.Type("hello"));
        Assert.Equal("e", Ws.Data(hello).GetProperty("side").GetString());

        await wa.SendAsync("ping", new { n = 1.5, rtt = 42 });
        var pong = await wa.WaitForAsync(Ws.Type("pong"));
        Assert.Equal(1.5, Ws.Data(pong).GetProperty("n").GetDouble());
        await wa.SendAsync("ready", true);
        await wb.SendAsync("ready", true);
        await wa.WaitForAsync(Ws.Type("start"), 7000);
        // снапшот — позиционный массив; первый после подключения ключевой (с препятствиями), следующие — без них
        var snap = Ws.Data(await wa.WaitForAsync(Ws.Type("snap")));
        Assert.Equal(12, snap.GetArrayLength());
        Assert.Equal(3, snap[7].GetArrayLength());
        Assert.Equal(JsonValueKind.Array, snap[10].ValueKind);
        var next = Ws.Data(await wa.WaitForAsync(m => Ws.Type("snap")(m) && Ws.Data(m)[0].GetInt32() > snap[0].GetInt32()));
        Assert.Equal(JsonValueKind.Null, next[10].ValueKind);

        await wa.SendAsync("in", new[] { 0, 0, 900, 470 });
        await wa.SendAsync("in", new object[] { "мусор", 1 });
        await Task.Delay(300);
        await wa.SendAsync("in", new[] { 2, 0, 0, 0 });
        await wa.WaitForAsync(m => Ws.Type("snap")(m) && Ws.Data(m)[11].EnumerateArray().Any(e => e[0].GetString() == "throw"));

        await wb.SendAsync("leave");
        var end = await wa.WaitForAsync(Ws.Type("end"));
        Assert.Equal(0, Ws.Data(end).GetProperty("winnerSeat").GetInt32());
    }

    [Fact]
    public async Task Клиент_старой_версии_протокола_получает_понятный_отказ()
    {
        var http = factory.CreateClient();
        var a = await GuestAsync(http);
        var created = await http.SendAsync(Authed(HttpMethod.Post, "/api/v1/rooms", a.Token, new { game = "snowcraft", mode = "duel" }));
        var room = (await created.Content.ReadFromJsonAsync<RoomTicket>())!;
        await using var old = await ConnectAsync(room.Ticket, version: "1");
        var buffer = new byte[256];
        var result = await old.Socket.ReceiveAsync(buffer, new CancellationTokenSource(5000).Token);
        Assert.Equal(WebSocketMessageType.Close, result.MessageType);
        Assert.Equal("protocol_outdated", old.Socket.CloseStatusDescription);
    }

    [Fact]
    public async Task Без_токена_и_с_плохим_кодом_понятные_ошибки()
    {
        var http = factory.CreateClient();
        var noAuth = await http.PostAsJsonAsync("/api/v1/rooms", new { game = "snowcraft", mode = "duel" });
        Assert.Equal(HttpStatusCode.Unauthorized, noAuth.StatusCode);
        Assert.Equal("application/problem+json", noAuth.Content.Headers.ContentType?.MediaType);
        Assert.Equal("unauthorized", (await noAuth.Content.ReadFromJsonAsync<Error>())!.Code);

        var g = await GuestAsync(http);
        var missing = await http.SendAsync(Authed(HttpMethod.Post, "/api/v1/rooms/abcdefghjk/seats", g.Token));
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        var problem = (await missing.Content.ReadFromJsonAsync<Error>())!;
        Assert.Equal("room_not_found", problem.Code);
        Assert.Equal(404, problem.Status);
    }

    [Fact]
    public async Task Неверный_запрос_даёт_400_с_ошибками_по_полям()
    {
        var http = factory.CreateClient();
        var g = await GuestAsync(http);
        var bad = await http.SendAsync(Authed(HttpMethod.Post, "/api/v1/rooms", g.Token, new { game = "Snow Craft!", mode = "" }));
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        var body = await bad.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("validation_failed", body.GetProperty("code").GetString());
        Assert.True(body.GetProperty("errors").TryGetProperty("game", out _));
        Assert.True(body.GetProperty("errors").TryGetProperty("mode", out _));
    }

    [Fact]
    public async Task Создание_комнаты_возвращает_201_и_Location()
    {
        var http = factory.CreateClient();
        var g = await GuestAsync(http);
        var res = await http.SendAsync(Authed(HttpMethod.Post, "/api/v1/rooms", g.Token, new { game = "snowcraft", mode = "duel" }));
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var room = await http.GetFromJsonAsync<JsonElement>(res.Headers.Location!);
        Assert.Equal("waiting", room.GetProperty("status").GetString());
        Assert.Equal(1, room.GetProperty("seatsTaken").GetInt32());
    }

    [Fact]
    public async Task OpenApi_и_health_доступны()
    {
        var http = factory.CreateClient();
        var doc = await http.GetFromJsonAsync<JsonElement>("/openapi/v1.json");
        Assert.True(doc.GetProperty("paths").TryGetProperty("/api/v1/rooms", out _));
        Assert.True(doc.GetProperty("paths").TryGetProperty("/api/v1/nick-scores/{game}", out _));
        Assert.False(doc.GetProperty("paths").TryGetProperty("/api/v1/leaderboards/{game}/{mode}", out _));
        Assert.Equal(HttpStatusCode.OK, (await http.GetAsync("/health")).StatusCode);
    }

    [Fact]
    public async Task Websocket_без_билета_отклоняется()
    {
        var client = factory.Server.CreateWebSocketClient();
        client.ConfigureRequest = r => r.Headers.Origin = "http://localhost:5080";
        await Assert.ThrowsAnyAsync<Exception>(() => client.ConnectAsync(new Uri(factory.Server.BaseAddress, "ws?ticket=bad"), CancellationToken.None));
    }

    [Fact]
    public async Task Гость_продлевается_с_тем_же_playerId_и_новым_ником()
    {
        var http = factory.CreateClient();
        var first = await GuestAsync(http);

        var renewed = await http.PostAsJsonAsync("/api/v1/guest-sessions", new { nick = "Новый Ник", token = first.Token });
        var r = (await renewed.Content.ReadFromJsonAsync<Guest>())!;
        Assert.Equal(first.PlayerId, r.PlayerId);
        Assert.Equal("Новый Ник", r.Nick);

        var keepNick = (await (await http.PostAsJsonAsync("/api/v1/guest-sessions", new { token = r.Token })).Content.ReadFromJsonAsync<Guest>())!;
        Assert.Equal(first.PlayerId, keepNick.PlayerId);
        Assert.Equal("Новый Ник", keepNick.Nick);

        var forged = (await (await http.PostAsJsonAsync("/api/v1/guest-sessions", new { token = first.Token + "x" })).Content.ReadFromJsonAsync<Guest>())!;
        Assert.NotEqual(first.PlayerId, forged.PlayerId);
    }

    [Fact]
    public async Task Создатель_вышел_до_матча_комната_закрыта()
    {
        var http = factory.CreateClient();
        var a = await GuestAsync(http);
        var b = await GuestAsync(http);
        var room = (await (await http.SendAsync(Authed(HttpMethod.Post, "/api/v1/rooms", a.Token, new { game = "snowcraft", mode = "duel" })))
            .Content.ReadFromJsonAsync<RoomTicket>())!;
        var join = (await (await http.SendAsync(Authed(HttpMethod.Post, $"/api/v1/rooms/{room.Code}/seats", b.Token)))
            .Content.ReadFromJsonAsync<RoomTicket>())!;
        await using var wa = await ConnectAsync(room.Ticket);
        await using var wb = await ConnectAsync(join.Ticket);
        await wa.WaitForAsync(Ws.Type("welcome"));
        await wb.WaitForAsync(Ws.Type("welcome"));

        await wa.SendAsync("leave");
        // второй игрок узнаёт причину из сообщения bye или из причины закрытия: что придёт первым — не гарантировано
        string? reason;
        try { reason = Ws.Data(await wb.WaitForAsync(Ws.Type("bye"))).GetProperty("code").GetString(); }
        catch (InvalidOperationException) { reason = wb.Socket.CloseStatusDescription; }
        Assert.Equal("owner_left", reason);
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync($"/api/v1/rooms/{room.Code}")).StatusCode);
    }

    [Fact]
    public async Task Ушёл_приглашённый_комната_ждёт_другого()
    {
        var http = factory.CreateClient();
        var a = await GuestAsync(http);
        var b = await GuestAsync(http);
        var room = (await (await http.SendAsync(Authed(HttpMethod.Post, "/api/v1/rooms", a.Token, new { game = "snowcraft", mode = "duel" })))
            .Content.ReadFromJsonAsync<RoomTicket>())!;
        var join = (await (await http.SendAsync(Authed(HttpMethod.Post, $"/api/v1/rooms/{room.Code}/seats", b.Token)))
            .Content.ReadFromJsonAsync<RoomTicket>())!;
        await using var wa = await ConnectAsync(room.Ticket);
        await using var wb = await ConnectAsync(join.Ticket);
        await wa.WaitForAsync(Ws.Type("welcome"));
        await wb.WaitForAsync(Ws.Type("welcome"));

        await wb.SendAsync("leave");
        await wa.WaitForAsync(m => Ws.Type("lobby")(m) && Ws.Data(m).GetProperty("players")[1].GetProperty("nick").ValueKind == JsonValueKind.Null);
        var state = await http.GetFromJsonAsync<JsonElement>($"/api/v1/rooms/{room.Code}");
        Assert.Equal("waiting", state.GetProperty("status").GetString());
        Assert.Equal(1, state.GetProperty("seatsTaken").GetInt32());
    }

    [Fact]
    public async Task Быстрая_игра_сводит_двух_игроков()
    {
        var http = factory.CreateClient();
        var a = await GuestAsync(http);
        var b = await GuestAsync(http);
        var first = http.SendAsync(Authed(HttpMethod.Post, "/api/v1/quick-matches", a.Token, new { game = "snowcraft", mode = "duel" }));
        await Task.Delay(200);
        var second = await http.SendAsync(Authed(HttpMethod.Post, "/api/v1/quick-matches", b.Token, new { game = "snowcraft", mode = "duel" }));
        var rb = await second.Content.ReadFromJsonAsync<JsonElement>();
        var ra = await (await first).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("matched", ra.GetProperty("status").GetString());
        Assert.Equal("matched", rb.GetProperty("status").GetString());
        Assert.Equal(ra.GetProperty("code").GetString(), rb.GetProperty("code").GetString());
        Assert.NotEqual(ra.GetProperty("seat").GetInt32(), rb.GetProperty("seat").GetInt32());
    }
}
