using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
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
    private sealed record Error(string Code, string Message);

    private async Task<Guest> GuestAsync(HttpClient http)
    {
        var res = await http.PostAsJsonAsync("/api/auth/guest", new { nick = (string?)null });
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

        public async Task SendAsync(string t, object? d = null)
        {
            var json = JsonSerializer.Serialize(new { t, d });
            await socket.SendAsync(Encoding.UTF8.GetBytes(json), WebSocketMessageType.Text, true, CancellationToken.None);
        }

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
                if (r.MessageType == WebSocketMessageType.Close) throw new InvalidOperationException("Сервер закрыл соединение");
                var msg = JsonDocument.Parse(ms.ToArray()).RootElement.Clone();
                _seen.Add(msg);
                if (match(msg)) return msg;
            }
        }

        public static Func<JsonElement, bool> Type(string t) => m => m.GetProperty("t").GetString() == t;

        public ValueTask DisposeAsync()
        {
            socket.Abort();
            socket.Dispose();
            return ValueTask.CompletedTask;
        }
    }

    private async Task<Ws> ConnectAsync(string ticket)
    {
        var client = factory.Server.CreateWebSocketClient();
        client.ConfigureRequest = r => r.Headers.Origin = "http://localhost:5080";
        var socket = await client.ConnectAsync(new Uri(factory.Server.BaseAddress, $"ws?ticket={Uri.EscapeDataString(ticket)}"), CancellationToken.None);
        return new Ws(socket);
    }

    [Fact]
    public async Task Дуэль_по_ссылке_от_создания_до_победы_по_неявке()
    {
        var http = factory.CreateClient();
        var a = await GuestAsync(http);
        var b = await GuestAsync(http);

        var created = await http.SendAsync(Authed(HttpMethod.Post, "/api/rooms", a.Token, new { game = "snowcraft", mode = "duel" }));
        created.EnsureSuccessStatusCode();
        var room = (await created.Content.ReadFromJsonAsync<RoomTicket>())!;
        Assert.Equal(10, room.Code.Length);

        var joined = await http.SendAsync(Authed(HttpMethod.Post, $"/api/rooms/{room.Code}/join", b.Token));
        var join = (await joined.Content.ReadFromJsonAsync<RoomTicket>())!;
        Assert.Equal(1, join.Seat);

        var c = await GuestAsync(http);
        var third = await http.SendAsync(Authed(HttpMethod.Post, $"/api/rooms/{room.Code}/join", c.Token));
        Assert.Equal(HttpStatusCode.Conflict, third.StatusCode);
        Assert.Equal("room_full", (await third.Content.ReadFromJsonAsync<Error>())!.Code);

        await using var wa = await ConnectAsync(room.Ticket);
        await using var wb = await ConnectAsync(join.Ticket);
        var hello = await wb.WaitForAsync(Ws.Type("hello"));
        Assert.Equal("e", hello.GetProperty("d").GetProperty("side").GetString());

        await wa.SendAsync("ping", new { n = 1 });
        await wa.WaitForAsync(Ws.Type("pong"));
        await wa.SendAsync("ready", true);
        await wb.SendAsync("ready", true);
        await wa.WaitForAsync(Ws.Type("start"), 7000);
        var snap = await wa.WaitForAsync(Ws.Type("snap"));
        Assert.Equal(3, snap.GetProperty("d").GetProperty("p").GetArrayLength());

        await wa.SendAsync("in", new[] { 0, 0, 900, 470 });
        await wa.SendAsync("in", new object[] { "мусор", 1 });
        await Task.Delay(300);
        await wa.SendAsync("in", new[] { 2, 0, 0, 0 });
        await wa.WaitForAsync(m => Ws.Type("snap")(m) && m.GetProperty("d").GetProperty("ev").EnumerateArray().Any(e => e[0].GetString() == "throw"));

        await wb.SendAsync("leave");
        var end = await wa.WaitForAsync(Ws.Type("end"));
        Assert.Equal(0, end.GetProperty("d").GetProperty("winnerSeat").GetInt32());
    }

    [Fact]
    public async Task Без_токена_и_с_плохим_кодом_понятные_ошибки()
    {
        var http = factory.CreateClient();
        var noAuth = await http.PostAsJsonAsync("/api/rooms", new { game = "snowcraft", mode = "duel" });
        Assert.Equal(HttpStatusCode.Unauthorized, noAuth.StatusCode);

        var g = await GuestAsync(http);
        var missing = await http.SendAsync(Authed(HttpMethod.Post, "/api/rooms/abcdefghjk/join", g.Token));
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("room_not_found", (await missing.Content.ReadFromJsonAsync<Error>())!.Code);
    }

    [Fact]
    public async Task Websocket_без_билета_отклоняется()
    {
        var client = factory.Server.CreateWebSocketClient();
        client.ConfigureRequest = r => r.Headers.Origin = "http://localhost:5080";
        await Assert.ThrowsAnyAsync<Exception>(() => client.ConnectAsync(new Uri(factory.Server.BaseAddress, "ws?ticket=bad"), CancellationToken.None));
    }

    [Fact]
    public async Task Быстрая_игра_сводит_двух_игроков()
    {
        var http = factory.CreateClient();
        var a = await GuestAsync(http);
        var b = await GuestAsync(http);
        var first = http.SendAsync(Authed(HttpMethod.Post, "/api/match/quick", a.Token, new { game = "snowcraft", mode = "duel" }));
        await Task.Delay(200);
        var second = await http.SendAsync(Authed(HttpMethod.Post, "/api/match/quick", b.Token, new { game = "snowcraft", mode = "duel" }));
        var rb = await second.Content.ReadFromJsonAsync<JsonElement>();
        var ra = await (await first).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("matched", ra.GetProperty("status").GetString());
        Assert.Equal("matched", rb.GetProperty("status").GetString());
        Assert.Equal(ra.GetProperty("code").GetString(), rb.GetProperty("code").GetString());
        Assert.NotEqual(ra.GetProperty("seat").GetInt32(), rb.GetProperty("seat").GetInt32());
    }
}
