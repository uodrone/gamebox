using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GameBox.Games.SnowCraft.Module;
using GameBox.Games.SnowCraft.Tests;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace GameBox.Server.Tests;

/// <summary>Рекорды по нику через HTTP: настоящий повтор партии, фильтр ников, администрирование, выключенный режим.</summary>
public sealed class NickScoreFlowTests(NickScoreFlowTests.Factory factory) : IClassFixture<NickScoreFlowTests.Factory>
{
    public const string AdminToken = "admin-test-token-0123456789";

    // Лимит POST /api/v1/nick-scores — 10 в минуту с IP (RateLimits.Results), а у тестового сервера один IP:
    // все тесты класса вместе отправляют ровно 10 результатов. Новый тест с отправкой — в отдельную фабрику.

    /// <summary>Сервер отдельной версии: рекорды по нику включены, без Identity.</summary>
    public sealed class Factory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("GameBox:TokenSecret", "test-secret-0123456789-0123456789-abcdef");
            builder.UseSetting("GameBox:StaticRoot", "");
            builder.UseSetting("GameBox:NickScores:Enabled", "true");
            builder.UseSetting("GameBox:NickScores:AdminToken", AdminToken);
            builder.UseSetting("GameBox:BlockedNickWords:0", "Конкурент");
        }
    }

    private static object Body(string nick, int? score = null)
    {
        var v = VectorFile.All.Single(x => x.Name == "solo-finished-lost");
        return new
        {
            nick,
            run = new
            {
                game = "snowcraft",
                seed = v.Seed,
                endTick = v.EndTick,
                log = v.Log.Select(r => r.ToArray()).ToArray(),
                score = score ?? v.Final.Score,
                version = SnowCraftModule.SimVersion,
            },
        };
    }

    /// <summary>Клиент «браузера»: свой гостевой токен, как у страницы игры.</summary>
    private async Task<HttpClient> BrowserAsync()
    {
        var http = factory.CreateClient();
        var guest = await (await http.PostAsJsonAsync("/api/v1/guest-sessions", new { nick = (string?)null })).Content.ReadFromJsonAsync<JsonElement>();
        http.DefaultRequestHeaders.Authorization = new("Bearer", guest.GetProperty("token").GetString());
        return http;
    }

    private static HttpRequestMessage Admin(HttpMethod method, string url, string? token = AdminToken)
    {
        var req = new HttpRequestMessage(method, url);
        if (token is not null) req.Headers.Add("X-Admin-Token", token);
        return req;
    }

    [Fact]
    public async Task Подтверждённый_результат_попадает_в_таблицу_а_подделанный_нет()
    {
        var http = await BrowserAsync();
        var nick = $"Игрок {Random.Shared.Next(100000, 999999)}";

        var res = await http.PostAsJsonAsync("/api/v1/nick-scores", Body(nick));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var r = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(r.GetProperty("accepted").GetBoolean());
        Assert.True(r.GetProperty("stored").GetBoolean());
        Assert.Equal(nick, r.GetProperty("nick").GetString());
        Assert.True(r.GetProperty("rank").GetInt32() >= 1);

        var fake = await (await http.PostAsJsonAsync("/api/v1/nick-scores", Body($"Читер {Random.Shared.Next(1000, 9999)}", score: 9999)))
            .Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(fake.GetProperty("accepted").GetBoolean());
        Assert.False(fake.GetProperty("stored").GetBoolean());

        var board = await http.GetFromJsonAsync<JsonElement>("/api/v1/nick-scores/snowcraft?limit=100");
        var nicks = board.GetProperty("top").EnumerateArray().Select(row => row.GetProperty("nick").GetString()).ToList();
        Assert.Contains(nick, nicks);
        Assert.DoesNotContain(nicks, n => n!.StartsWith("Читер", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("хуууй", HttpStatusCode.UnprocessableEntity)]
    [InlineData("Конкурент", HttpStatusCode.UnprocessableEntity)]
    [InlineData("x", HttpStatusCode.BadRequest)]
    [InlineData("<b>", HttpStatusCode.BadRequest)]
    public async Task Недопустимый_ник_отклоняется(string nick, HttpStatusCode expected)
    {
        var res = await (await BrowserAsync()).PostAsJsonAsync("/api/v1/nick-scores", Body(nick));
        Assert.Equal(expected, res.StatusCode);
    }

    [Fact]
    public async Task Без_гостевого_токена_результат_не_принимается()
    {
        var res = await factory.CreateClient().PostAsJsonAsync("/api/v1/nick-scores", Body("Аноним"));
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Ник_другого_браузера_занят()
    {
        var nick = $"Хозяин{Random.Shared.Next(100000, 999999)}";
        var owner = await (await (await BrowserAsync()).PostAsJsonAsync("/api/v1/nick-scores", Body(nick))).Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(owner.GetProperty("stored").GetBoolean());

        var stranger = await (await (await BrowserAsync()).PostAsJsonAsync("/api/v1/nick-scores", Body(nick))).Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(stranger.GetProperty("stored").GetBoolean());
        Assert.Equal("nick_taken", stranger.GetProperty("reason").GetString());
    }

    [Fact]
    public async Task Администратор_скрывает_и_возвращает_ник()
    {
        var http = await BrowserAsync();
        var nick = $"Спорный{Random.Shared.Next(100000, 999999)}";
        var url = $"/api/v1/nick-scores/snowcraft/hidden/{Uri.EscapeDataString(nick)}";

        Assert.Equal(HttpStatusCode.Forbidden, (await http.SendAsync(Admin(HttpMethod.Put, url, token: null))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await http.SendAsync(Admin(HttpMethod.Put, url, token: "wrong"))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await http.SendAsync(Admin(HttpMethod.Put, url))).StatusCode);

        var hidden = await (await http.SendAsync(Admin(HttpMethod.Get, "/api/v1/nick-scores/snowcraft/hidden"))).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains(hidden.EnumerateArray(), h => h.GetProperty("nick").GetString() == nick);

        var r = await (await http.PostAsJsonAsync("/api/v1/nick-scores", Body(nick))).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("nick_blocked", r.GetProperty("reason").GetString());

        Assert.Equal(HttpStatusCode.NoContent, (await http.SendAsync(Admin(HttpMethod.Delete, url))).StatusCode);
    }

    [Fact]
    public async Task На_платформе_рекорды_по_нику_выключены()
    {
        await using var platform = new DuelFlowTests.Factory();
        var http = platform.CreateClient();
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync("/api/v1/nick-scores/snowcraft")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.SendAsync(Admin(HttpMethod.Get, "/api/v1/nick-scores/snowcraft/hidden"))).StatusCode);
    }

    [Fact]
    public async Task Неизвестная_игра_404()
    {
        var res = await factory.CreateClient().GetAsync("/api/v1/nick-scores/nope");
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }
}
