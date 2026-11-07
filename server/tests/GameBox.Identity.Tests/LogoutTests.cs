using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using GameBox.Identity.Features.Accounts.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace GameBox.Identity.Tests;

/// <summary>Выход из игры: завершение входа на Identity (endsession) и отзыв refresh-токена.</summary>
public sealed partial class LogoutTests(IdentityFactory factory) : IClassFixture<IdentityFactory>
{
    private const string Password = "Snow!Ball2026";
    private const string Callback = "http://localhost:5080/auth/callback.html";

    private async Task<HttpClient> SignedInAsync()
    {
        var email = $"out-{Guid.NewGuid():N}@example.test";
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, Nick = "Уходящий", CreatedAt = DateTimeOffset.UtcNow };
            Assert.True((await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().CreateAsync(user, Password)).Succeeded);
        }
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var page = await client.GetStringAsync("/Account/Login");
        var login = await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.Email"] = email,
            ["Input.Password"] = Password,
            ["__RequestVerificationToken"] = AntiforgeryToken().Match(page).Groups[1].Value,
        }));
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        return client;
    }

    private static string EndSessionUrl(string redirect) =>
        $"/connect/endsession?client_id=gamebox-web&post_logout_redirect_uri={Uri.EscapeDataString(redirect)}&state=st-42";

    [Fact]
    public async Task Выход_завершает_вход_на_Identity_и_возвращает_в_игру_со_state()
    {
        var client = await SignedInAsync();
        Assert.Contains("Способы входа", await client.GetStringAsync("/"));

        var res = await client.GetAsync(EndSessionUrl(Callback));
        Assert.Equal(HttpStatusCode.Redirect, res.StatusCode);
        var location = res.Headers.Location!.ToString();
        Assert.StartsWith(Callback, location);
        Assert.Contains("state=st-42", location);

        // следующий «Войти» снова спрашивает пароль
        Assert.DoesNotContain("Способы входа", await client.GetStringAsync("/"));
    }

    [Fact]
    public async Task Чужой_адрес_возврата_после_выхода_отклоняется()
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var res = await client.GetAsync(EndSessionUrl("https://evil.example/"));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Отозванный_refresh_токен_больше_не_работает()
    {
        var http = factory.CreateClient();
        var issued = JsonDocument.Parse(await (await http.PostAsync("/connect/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "urn:gamebox:grant-type:guest",
            ["client_id"] = "gamebox-web",
            ["scope"] = "gamebox offline_access",
        }))).Content.ReadAsStringAsync()).RootElement;
        var refresh = issued.GetProperty("refresh_token").GetString()!;

        var revoke = await http.PostAsync("/connect/revoke", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["client_id"] = "gamebox-web",
            ["token"] = refresh,
            ["token_type_hint"] = "refresh_token",
        }));
        Assert.Equal(HttpStatusCode.OK, revoke.StatusCode);

        var again = await http.PostAsync("/connect/token", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["client_id"] = "gamebox-web",
            ["refresh_token"] = refresh,
        }));
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();
}
