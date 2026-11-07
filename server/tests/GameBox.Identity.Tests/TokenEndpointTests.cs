using System.Net;
using System.Text;
using System.Text.Json;

namespace GameBox.Identity.Tests;

/// <summary>/connect/token: гостевой вход, обновление, отказ в неизвестном grant.</summary>
public sealed class TokenEndpointTests(IdentityFactory factory) : IClassFixture<IdentityFactory>
{
    private async Task<(HttpStatusCode Status, JsonElement Body)> TokenAsync(Dictionary<string, string> fields)
    {
        var res = await factory.CreateClient().PostAsync("/connect/token", new FormUrlEncodedContent(fields));
        return (res.StatusCode, JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement.Clone());
    }

    private static JsonElement Claims(string jwt)
    {
        var part = jwt.Split('.')[1].Replace('-', '+').Replace('_', '/');
        part = part.PadRight(part.Length + (4 - part.Length % 4) % 4, '=');
        return JsonDocument.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(part))).RootElement.Clone();
    }

    [Fact]
    public async Task Гость_получает_JWT_с_нужными_claims_и_refresh()
    {
        var (status, body) = await TokenAsync(new()
        {
            ["grant_type"] = "urn:gamebox:grant-type:guest",
            ["client_id"] = "gamebox-web",
            ["scope"] = "gamebox offline_access",
            ["nick"] = "Снежок",
        });
        Assert.Equal(HttpStatusCode.OK, status);
        var claims = Claims(body.GetProperty("access_token").GetString()!);
        Assert.StartsWith("guest:", claims.GetProperty("sub").GetString());
        Assert.Equal("Снежок", claims.GetProperty("name").GetString());
        Assert.Equal("guest", claims.GetProperty("player_type").GetString());
        Assert.Equal("gamebox", claims.GetProperty("aud").GetString());
        Assert.Equal("http://localhost/", claims.GetProperty("iss").GetString());
        Assert.InRange(body.GetProperty("expires_in").GetInt32(), 800, 900); // 15 минут (ТЗ 5)

        var (refreshStatus, refreshed) = await TokenAsync(new()
        {
            ["grant_type"] = "refresh_token",
            ["client_id"] = "gamebox-web",
            ["refresh_token"] = body.GetProperty("refresh_token").GetString()!,
        });
        Assert.Equal(HttpStatusCode.OK, refreshStatus);
        Assert.Equal(claims.GetProperty("sub").GetString(), Claims(refreshed.GetProperty("access_token").GetString()!).GetProperty("sub").GetString());
    }

    [Fact]
    public async Task Недопустимый_ник_гостя_заменяется_сгенерированным()
    {
        var (_, body) = await TokenAsync(new()
        {
            ["grant_type"] = "urn:gamebox:grant-type:guest",
            ["client_id"] = "gamebox-web",
            ["scope"] = "gamebox",
            ["nick"] = "admin<script>",
        });
        var nick = Claims(body.GetProperty("access_token").GetString()!).GetProperty("name").GetString();
        Assert.NotEqual("admin<script>", nick);
        Assert.False(string.IsNullOrEmpty(nick));
    }

    [Fact]
    public async Task Неизвестный_клиент_и_grant_отклоняются()
    {
        var (badClient, _) = await TokenAsync(new() { ["grant_type"] = "urn:gamebox:grant-type:guest", ["client_id"] = "evil" });
        Assert.Equal(HttpStatusCode.Unauthorized, badClient); // invalid_client по RFC 6749
        var (badGrant, _) = await TokenAsync(new() { ["grant_type"] = "password", ["client_id"] = "gamebox-web", ["username"] = "a", ["password"] = "b" });
        Assert.Equal(HttpStatusCode.BadRequest, badGrant);
    }

    [Fact]
    public async Task Discovery_и_JWKS_опубликованы()
    {
        var http = factory.CreateClient();
        var discovery = JsonDocument.Parse(await http.GetStringAsync("/.well-known/openid-configuration")).RootElement;
        Assert.Equal("http://localhost/", discovery.GetProperty("issuer").GetString());
        Assert.Contains(discovery.GetProperty("grant_types_supported").EnumerateArray(), g => g.GetString() == "urn:gamebox:grant-type:guest");
        var jwks = JsonDocument.Parse(await http.GetStringAsync("/.well-known/jwks")).RootElement;
        Assert.Equal("RSA", jwks.GetProperty("keys")[0].GetProperty("kty").GetString());
    }

    [Fact]
    public async Task Авторизация_без_входа_ведёт_на_страницу_входа()
    {
        var http = factory.CreateClient(new() { AllowAutoRedirect = false });
        var res = await http.GetAsync("/connect/authorize?client_id=gamebox-web&response_type=code&redirect_uri=http%3A%2F%2Flocalhost%3A5080%2Fauth%2Fcallback.html&scope=openid%20gamebox&code_challenge=E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM&code_challenge_method=S256");
        Assert.Equal(HttpStatusCode.Redirect, res.StatusCode);
        Assert.Contains("/Account/Login", res.Headers.Location!.ToString());

        var wrongRedirect = await http.GetAsync("/connect/authorize?client_id=gamebox-web&response_type=code&redirect_uri=https%3A%2F%2Fevil.example%2F&scope=openid&code_challenge=E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM&code_challenge_method=S256");
        Assert.Equal(HttpStatusCode.BadRequest, wrongRedirect.StatusCode);
    }
}
