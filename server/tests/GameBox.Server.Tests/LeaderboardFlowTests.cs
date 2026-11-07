using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GameBox.Games.SnowCraft.Module;
using GameBox.Games.SnowCraft.Tests;

namespace GameBox.Server.Tests;

/// <summary>Таблицы лидеров через HTTP: соло аккаунта и гостя, дуэль аккаунтов (хранилище в памяти).</summary>
public sealed class LeaderboardFlowTests(DuelFlowTests.Factory factory) : IClassFixture<DuelFlowTests.Factory>
{
    private sealed record Login(string Token, string PlayerId, string Nick, bool IsGuest);
    private sealed record RoomTicket(string Code, string Ticket, int Seat);

    private async Task<Login> DevAccountAsync(HttpClient http, string nick)
    {
        var res = await http.PostAsJsonAsync("/api/v1/dev-sessions", new { nick });
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<Login>())!;
    }

    private static HttpRequestMessage Authed(HttpMethod method, string url, string token, object? body = null)
    {
        var req = new HttpRequestMessage(method, url);
        if (method != HttpMethod.Get) req.Content = JsonContent.Create(body ?? new { });
        req.Headers.Authorization = new("Bearer", token);
        return req;
    }

    private static object SoloBody(VectorFile.Vector v) => new
    {
        game = "snowcraft",
        seed = v.Seed,
        endTick = v.EndTick,
        log = v.Log.Select(r => r.ToArray()).ToArray(),
        score = v.Final.Score,
        version = SnowCraftModule.SimVersion,
    };

    [Fact]
    public async Task Соло_аккаунта_попадает_в_таблицу_а_гостя_нет()
    {
        var http = factory.CreateClient();
        var v = VectorFile.All.Single(x => x.Name == "solo-finished-lost");
        var nick = $"Тест{Random.Shared.Next(1000, 9999)}";
        var me = await DevAccountAsync(http, nick);
        Assert.False(me.IsGuest);

        var res = await http.SendAsync(Authed(HttpMethod.Post, "/api/v1/solo-results", me.Token, SoloBody(v)));
        var r = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(r.GetProperty("accepted").GetBoolean());
        Assert.True(r.GetProperty("stored").GetBoolean());
        Assert.True(r.GetProperty("rank").GetInt32() >= 1);

        var board = await (await http.SendAsync(Authed(HttpMethod.Get, "/api/v1/leaderboards/snowcraft/solo", me.Token)))
            .Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(nick, board.GetProperty("me").GetProperty("nick").GetString());
        Assert.Contains(board.GetProperty("top").EnumerateArray(), row => row.GetProperty("isMe").GetBoolean());

        var guest = await (await http.PostAsJsonAsync("/api/v1/guest-sessions", new { })).Content.ReadFromJsonAsync<Login>();
        var g = await (await http.SendAsync(Authed(HttpMethod.Post, "/api/v1/solo-results", guest!.Token, SoloBody(v))))
            .Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(g.GetProperty("accepted").GetBoolean());
        Assert.False(g.GetProperty("stored").GetBoolean());
        Assert.Equal("guest_not_stored", g.GetProperty("reason").GetString());
    }

    [Fact]
    public async Task Тот_же_ник_dev_аккаунта_даёт_того_же_игрока()
    {
        var http = factory.CreateClient();
        var a = await DevAccountAsync(http, "Постоянный");
        var b = await DevAccountAsync(http, "постоянный");
        Assert.Equal(a.PlayerId, b.PlayerId);
    }

    [Fact]
    public async Task Неизвестная_таблица_404()
    {
        var res = await factory.CreateClient().GetAsync("/api/v1/leaderboards/nope/solo");
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }

    [Fact]
    public async Task Победа_в_дуэли_аккаунтов_записывается_в_таблицу()
    {
        var http = factory.CreateClient();
        var a = await DevAccountAsync(http, $"Победитель{Random.Shared.Next(1000, 9999)}");
        var b = await DevAccountAsync(http, $"Ушедший{Random.Shared.Next(1000, 9999)}");
        var room = (await (await http.SendAsync(Authed(HttpMethod.Post, "/api/v1/rooms", a.Token, new { game = "snowcraft", mode = "duel" })))
            .Content.ReadFromJsonAsync<RoomTicket>())!;
        var join = (await (await http.SendAsync(Authed(HttpMethod.Post, $"/api/v1/rooms/{room.Code}/seats", b.Token)))
            .Content.ReadFromJsonAsync<RoomTicket>())!;

        await using var wa = await ConnectAsync(room.Ticket);
        await using var wb = await ConnectAsync(join.Ticket);
        await wa.WaitForAsync(DuelFlowTests.Ws.Type("hello"));
        await wb.WaitForAsync(DuelFlowTests.Ws.Type("hello"));
        await wa.SendAsync("ready", true);
        await wb.SendAsync("ready", true);
        await wa.WaitForAsync(DuelFlowTests.Ws.Type("start"), 7000);
        await wb.SendAsync("leave");
        await wa.WaitForAsync(DuelFlowTests.Ws.Type("end"));

        // запись матча идёт в фоне: ждём немного
        JsonElement me = default;
        for (var i = 0; i < 30; i++)
        {
            var board = await (await http.SendAsync(Authed(HttpMethod.Get, "/api/v1/leaderboards/snowcraft/duel?limit=100", a.Token)))
                .Content.ReadFromJsonAsync<JsonElement>();
            me = board.GetProperty("me");
            if (me.ValueKind == JsonValueKind.Object) break;
            await Task.Delay(100);
        }
        Assert.Equal(JsonValueKind.Object, me.ValueKind);
        Assert.Equal(1, me.GetProperty("value").GetInt64());
    }

    private async Task<DuelFlowTests.Ws> ConnectAsync(string ticket)
    {
        var client = factory.Server.CreateWebSocketClient();
        client.ConfigureRequest = r => r.Headers.Origin = "http://localhost:5080";
        var socket = await client.ConnectAsync(new Uri(factory.Server.BaseAddress, $"ws?ticket={Uri.EscapeDataString(ticket)}&v=2"), CancellationToken.None);
        return new DuelFlowTests.Ws(socket);
    }
}
