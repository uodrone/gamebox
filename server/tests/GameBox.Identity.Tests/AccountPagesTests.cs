using System.Net;
using System.Text.RegularExpressions;
using GameBox.Identity.Features.Accounts.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace GameBox.Identity.Tests;

/// <summary>Страницы аккаунта отрисовываются для вошедшего пользователя и меняют ник через форму.</summary>
public sealed partial class AccountPagesTests(IdentityFactory factory) : IClassFixture<IdentityFactory>
{
    private const string Password = "Snow!Ball2026";

    private async Task<(HttpClient Client, string Email)> SignedInAsync()
    {
        var email = $"page-{Guid.NewGuid():N}@example.test";
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, Nick = "Страничный", CreatedAt = DateTimeOffset.UtcNow };
            Assert.True((await users.CreateAsync(user, Password)).Succeeded);
        }
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var login = await PostFormAsync(client, "/Account/Login", new() { ["Input.Email"] = email, ["Input.Password"] = Password });
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        return (client, email);
    }

    private static async Task<HttpResponseMessage> PostFormAsync(HttpClient client, string url, Dictionary<string, string> fields)
    {
        var page = await client.GetStringAsync(url);
        fields["__RequestVerificationToken"] = AntiforgeryToken().Match(page).Groups[1].Value;
        return await client.PostAsync(url, new FormUrlEncodedContent(fields));
    }

    [Fact]
    public async Task Страница_аккаунта_показывает_профиль_и_способы_входа()
    {
        var (client, email) = await SignedInAsync();
        var home = await client.GetStringAsync("/");
        Assert.Contains("Страничный", home);
        Assert.Contains(email, home);
        Assert.Contains("Способы входа", home);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Account/Manage/Nick")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Account/Manage/Password")).StatusCode);
    }

    [Fact]
    public async Task Ник_меняется_через_форму_с_уведомлением()
    {
        var (client, _) = await SignedInAsync();
        var saved = await PostFormAsync(client, "/Account/Manage/Nick", new() { ["Input.Nick"] = "Метелица" });
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        var home = await client.GetStringAsync("/");
        Assert.Contains("Метелица", home);
        Assert.Contains("Ник изменён", home);

        var bad = await PostFormAsync(client, "/Account/Manage/Nick", new() { ["Input.Nick"] = "<b>" });
        Assert.Equal(HttpStatusCode.OK, bad.StatusCode); // форма с ошибкой поля
    }

    [Fact]
    public async Task Без_входа_управление_аккаунтом_ведёт_на_вход()
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var res = await client.GetAsync("/Account/Manage/Password");
        Assert.Equal(HttpStatusCode.Redirect, res.StatusCode);
        Assert.Contains("/Account/Login", res.Headers.Location!.ToString());
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();
}
