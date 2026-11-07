using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using GameBox.Games.SnowCraft.Module;
using GameBox.Games.SnowCraft.Tests;
using GameBox.Server.Shared.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace GameBox.Server.Tests;

/// <summary>
/// Токены Identity Server (RS256): сервер игр проверяет их локально по ключам Identity.
/// Метаданные Identity подменены статической конфигурацией с тестовым ключом.
/// </summary>
public sealed class IdentityTokenTests(IdentityTokenTests.Factory factory) : IClassFixture<IdentityTokenTests.Factory>
{
    public const string Issuer = "http://identity.test/";

    public sealed class Factory : WebApplicationFactory<Program>
    {
        public RsaSecurityKey Key { get; } = new(RSA.Create(2048)) { KeyId = "test-key" };

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("GameBox:TokenSecret", "test-secret-0123456789-0123456789-abcdef");
            builder.UseSetting("GameBox:StaticRoot", "");
            builder.UseSetting("GameBox:IdentityAuthority", Issuer);
            builder.UseSetting("GameBox:IdentityRequireHttps", "false");
            builder.ConfigureTestServices(s => s.PostConfigure<JwtBearerOptions>(PlayerAuthenticationSchemes.Identity, o =>
            {
                var config = new OpenIdConnectConfiguration { Issuer = Issuer };
                config.SigningKeys.Add(Key);
                o.Configuration = config;
                o.ConfigurationManager = null;
                o.TokenValidationParameters.ValidIssuer = Issuer;
                o.TokenValidationParameters.IssuerSigningKey = Key;
            }));
        }
    }

    private string Token(string playerType, SecurityKey? key = null, string audience = "gamebox", DateTime? expires = null, string sub = "acc-42", string name = "Аккаунт") =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = audience,
            Expires = expires ?? DateTime.UtcNow.AddMinutes(15),
            NotBefore = (expires ?? DateTime.UtcNow.AddMinutes(15)).AddMinutes(-30),
            Subject = new ClaimsIdentity([new Claim("sub", sub), new Claim("name", name), new Claim("player_type", playerType)]),
            SigningCredentials = new SigningCredentials(key ?? factory.Key, SecurityAlgorithms.RsaSha256),
            TokenType = "at+jwt",
        });

    private async Task<HttpResponseMessage> CreateRoomAsync(string token)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/rooms") { Content = JsonContent.Create(new { game = "snowcraft", mode = "duel" }) };
        req.Headers.Authorization = new("Bearer", token);
        return await factory.CreateClient().SendAsync(req);
    }

    [Fact]
    public async Task Токен_Identity_принимается()
    {
        Assert.Equal(HttpStatusCode.Created, (await CreateRoomAsync(Token("guest", sub: "guest:1"))).StatusCode);
    }

    [Fact]
    public async Task Чужая_подпись_аудитория_и_истёкший_срок_отклоняются()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await CreateRoomAsync(Token("guest", key: new RsaSecurityKey(RSA.Create(2048))))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await CreateRoomAsync(Token("guest", audience: "other"))).StatusCode);
        var expired = await CreateRoomAsync(Token("guest", expires: DateTime.UtcNow.AddMinutes(-5)));
        Assert.Equal(HttpStatusCode.Unauthorized, expired.StatusCode);
        Assert.Equal("unauthorized", (await expired.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString());
    }

    [Fact]
    public async Task Аккаунт_попадает_в_таблицу_а_гость_нет()
    {
        var v = VectorFile.All.Single(x => x.Name == "solo-finished-lost");
        var body = new { game = "snowcraft", seed = v.Seed, endTick = v.EndTick, log = v.Log.Select(r => r.ToArray()).ToArray(), score = v.Final.Score, version = SnowCraftModule.SimVersion };
        async Task<JsonElement> SubmitAsync(string token)
        {
            var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/solo-results") { Content = JsonContent.Create(body) };
            req.Headers.Authorization = new("Bearer", token);
            return await (await factory.CreateClient().SendAsync(req)).Content.ReadFromJsonAsync<JsonElement>();
        }
        var account = await SubmitAsync(Token("account", sub: $"acc-{Guid.NewGuid():N}", name: "Аккаунт Identity"));
        Assert.True(account.GetProperty("stored").GetBoolean());
        var guest = await SubmitAsync(Token("guest", sub: $"guest:{Guid.NewGuid():N}"));
        Assert.Equal("guest_not_stored", guest.GetProperty("reason").GetString());
    }

    [Fact]
    public async Task Собственные_HS256_токены_разработки_продолжают_работать()
    {
        var http = factory.CreateClient();
        var guest = await (await http.PostAsJsonAsync("/api/v1/guest-sessions", new { nick = (string?)null })).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.Created, (await CreateRoomAsync(guest.GetProperty("token").GetString()!)).StatusCode);
    }

    private string ServiceToken(SecurityKey? key = null) => Token("service", key: key, sub: "service:identity", name: "Identity");

    private async Task<HttpResponseMessage> EraseAsync(string playerId, string token)
    {
        var req = new HttpRequestMessage(HttpMethod.Delete, $"/api/v1/players/{playerId}");
        req.Headers.Authorization = new("Bearer", token);
        return await factory.CreateClient().SendAsync(req);
    }

    private async Task<JsonElement> SubmitSoloAsync(string token)
    {
        var v = VectorFile.All.Single(x => x.Name == "solo-finished-lost");
        var body = new { game = "snowcraft", seed = v.Seed, endTick = v.EndTick, log = v.Log.Select(r => r.ToArray()).ToArray(), score = v.Final.Score, version = SnowCraftModule.SimVersion };
        var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/solo-results") { Content = JsonContent.Create(body) };
        req.Headers.Authorization = new("Bearer", token);
        return await (await factory.CreateClient().SendAsync(req)).Content.ReadFromJsonAsync<JsonElement>();
    }

    private async Task<bool> OnSoloBoardAsync(string nick)
    {
        var board = await factory.CreateClient().GetFromJsonAsync<JsonElement>("/api/v1/leaderboards/snowcraft/solo?limit=100");
        return board.GetProperty("top").EnumerateArray().Any(r => r.GetProperty("nick").GetString() == nick);
    }

    [Fact]
    public async Task Удаление_аккаунта_стирает_данные_и_не_даёт_вернуть_их_живым_токеном()
    {
        var id = $"acc-{Guid.NewGuid():N}";
        var nick = $"Стираемый{Random.Shared.Next(1000)}";
        var player = Token("account", sub: id, name: nick);
        Assert.True((await SubmitSoloAsync(player)).GetProperty("stored").GetBoolean());
        Assert.True(await OnSoloBoardAsync(nick));

        Assert.Equal(HttpStatusCode.NoContent, (await EraseAsync(id, ServiceToken())).StatusCode);
        Assert.False(await OnSoloBoardAsync(nick));

        // токен игрока ещё действует (до 15 минут), но результаты удалённого аккаунта не сохраняются
        var after = await SubmitSoloAsync(player);
        Assert.False(after.GetProperty("stored").GetBoolean());
        Assert.Equal("account_deleted", after.GetProperty("reason").GetString());
        Assert.False(await OnSoloBoardAsync(nick));

        Assert.Equal(HttpStatusCode.NoContent, (await EraseAsync(id, ServiceToken())).StatusCode); // повтор безопасен
    }

    [Fact]
    public async Task Стирать_данные_может_только_Identity_и_сервисный_токен_не_игрок()
    {
        var id = $"acc-{Guid.NewGuid():N}";
        Assert.Equal(HttpStatusCode.Forbidden, (await EraseAsync(id, Token("account", sub: id))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await EraseAsync(id, ServiceToken(new RsaSecurityKey(RSA.Create(2048))))).StatusCode);
        var http = factory.CreateClient();
        var guest = await (await http.PostAsJsonAsync("/api/v1/guest-sessions", new { nick = (string?)null })).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.Unauthorized, (await EraseAsync(id, guest.GetProperty("token").GetString()!)).StatusCode);
        // сервисный токен не открывает игровые эндпоинты
        Assert.Equal(HttpStatusCode.Forbidden, (await CreateRoomAsync(ServiceToken())).StatusCode);
    }

    [Fact]
    public async Task Способы_входа_сообщают_адрес_Identity()
    {
        var m = await factory.CreateClient().GetFromJsonAsync<JsonElement>("/api/v1/auth-methods");
        Assert.Equal(Issuer, m.GetProperty("identity").GetString());
        Assert.Equal("gamebox-web", m.GetProperty("clientId").GetString());
    }
}
