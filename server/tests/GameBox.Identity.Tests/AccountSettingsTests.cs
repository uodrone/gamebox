using System.Security.Claims;
using GameBox.Identity.Features.Accounts.Dtos;
using GameBox.Identity.Features.Accounts.Entities;
using GameBox.Identity.Features.Accounts.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace GameBox.Identity.Tests;

/// <summary>Страница аккаунта: ник, смена и установка пароля, привязка и отвязка внешних способов входа.</summary>
public sealed class AccountSettingsTests(IdentityFactory factory) : IClassFixture<IdentityFactory>
{
    private const string Password = "Snow!Ball2026";

    private async Task<T> InScopeAsync<T>(Func<IServiceProvider, Task<T>> action)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        return await action(scope.ServiceProvider);
    }

    /// <summary>Подтверждённый аккаунт: с паролем или только с внешним входом (как после регистрации через Google).</summary>
    private Task<(string Id, string Email)> CreateUserAsync(bool withPassword = true, string? externalKey = null) =>
        InScopeAsync(async sp =>
        {
            var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
            var email = $"user-{Guid.NewGuid():N}@example.test";
            var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, Nick = "Игрок", CreatedAt = DateTimeOffset.UtcNow };
            Assert.True((withPassword ? await users.CreateAsync(user, Password) : await users.CreateAsync(user)).Succeeded);
            if (externalKey is not null) Assert.True((await users.AddLoginAsync(user, new UserLoginInfo("Google", externalKey, "Google"))).Succeeded);
            return (user.Id, email);
        });

    private Task<T> AsUserAsync<T>(string userId, Func<IAccountSettingsService, ClaimsPrincipal, Task<T>> action) =>
        InScopeAsync(async sp =>
        {
            var user = await sp.GetRequiredService<UserManager<ApplicationUser>>().FindByIdAsync(userId);
            var principal = await sp.GetRequiredService<SignInManager<ApplicationUser>>().CreateUserPrincipalAsync(user!);
            return await action(sp.GetRequiredService<IAccountSettingsService>(), principal);
        });

    private Task<LoginOutcome> LoginAsync(string email, string password) =>
        InScopeAsync(sp => sp.GetRequiredService<IAccountService>().LoginAsync(new LoginRequest { Email = email, Password = password }));

    [Fact]
    public async Task Ник_меняется_а_недопустимый_отклоняется()
    {
        var (id, _) = await CreateUserAsync();
        Assert.True((await AsUserAsync(id, (s, p) => s.ChangeNickAsync(p, new ChangeNickRequest { Nick = "  Снежный   Барс " }))).Succeeded);
        Assert.Equal("Снежный Барс", (await AsUserAsync(id, (s, p) => s.GetProfileAsync(p)))!.Nick);

        var bad = await AsUserAsync(id, (s, p) => s.ChangeNickAsync(p, new ChangeNickRequest { Nick = "<b>" }));
        Assert.False(bad.Succeeded);
        Assert.Contains(bad.Errors, e => e.Key == nameof(ChangeNickRequest.Nick));
    }

    [Fact]
    public async Task Смена_пароля_требует_текущий_и_присылает_письмо()
    {
        var (id, email) = await CreateUserAsync();
        var wrong = await AsUserAsync(id, (s, p) => s.ChangePasswordAsync(p, new ChangePasswordRequest { CurrentPassword = "Wrong!Pass1", Password = "Ice!Fort2027", ConfirmPassword = "Ice!Fort2027" }, default));
        Assert.Contains(wrong.Errors, e => e.Key == nameof(ChangePasswordRequest.CurrentPassword));
        var empty = await AsUserAsync(id, (s, p) => s.ChangePasswordAsync(p, new ChangePasswordRequest { Password = "Ice!Fort2027", ConfirmPassword = "Ice!Fort2027" }, default));
        Assert.Contains(empty.Errors, e => e.Key == nameof(ChangePasswordRequest.CurrentPassword));
        var weak = await AsUserAsync(id, (s, p) => s.ChangePasswordAsync(p, new ChangePasswordRequest { CurrentPassword = Password, Password = "weakpass", ConfirmPassword = "weakpass" }, default));
        Assert.Contains(weak.Errors, e => e.Key == nameof(ChangePasswordRequest.Password));

        var ok = await AsUserAsync(id, (s, p) => s.ChangePasswordAsync(p, new ChangePasswordRequest { CurrentPassword = Password, Password = "Ice!Fort2027", ConfirmPassword = "Ice!Fort2027" }, default));
        Assert.True(ok.Succeeded);
        Assert.Contains("Пароль изменён", factory.Mail.LastTo(email)!.Subject);
        Assert.Equal(LoginOutcome.Success, await LoginAsync(email, "Ice!Fort2027"));
        Assert.Equal(LoginOutcome.InvalidCredentials, await LoginAsync(email, Password));
    }

    [Fact]
    public async Task Единственный_внешний_вход_нельзя_отвязать_пока_не_задан_пароль()
    {
        var key = $"g-{Guid.NewGuid():N}";
        var (id, email) = await CreateUserAsync(withPassword: false, externalKey: key);
        var profile = await AsUserAsync(id, (s, p) => s.GetProfileAsync(p));
        Assert.False(profile!.HasPassword);
        Assert.False(profile.CanRemoveLogin);
        Assert.False((await AsUserAsync(id, (s, p) => s.RemoveLoginAsync(p, "Google", key))).Succeeded);

        // первый пароль задаётся без текущего
        Assert.True((await AsUserAsync(id, (s, p) => s.ChangePasswordAsync(p, new ChangePasswordRequest { Password = "Ice!Fort2027", ConfirmPassword = "Ice!Fort2027" }, default))).Succeeded);
        Assert.Equal(LoginOutcome.Success, await LoginAsync(email, "Ice!Fort2027"));

        Assert.True((await AsUserAsync(id, (s, p) => s.RemoveLoginAsync(p, "Google", key))).Succeeded);
        Assert.Empty((await AsUserAsync(id, (s, p) => s.GetProfileAsync(p)))!.Logins);
    }

    [Fact]
    public async Task Внешний_вход_привязывается_только_к_одному_аккаунту()
    {
        var key = $"g-{Guid.NewGuid():N}";
        var info = new ExternalLoginInfo(new ClaimsPrincipal(new ClaimsIdentity()), "Google", key, "Google");
        var (first, _) = await CreateUserAsync();
        var (second, _) = await CreateUserAsync();

        Assert.True((await AsUserAsync(first, (s, p) => s.LinkLoginAsync(p, info))).Succeeded);
        var profile = await AsUserAsync(first, (s, p) => s.GetProfileAsync(p));
        Assert.Single(profile!.Logins);
        Assert.True(profile.CanRemoveLogin); // есть пароль

        var taken = await AsUserAsync(second, (s, p) => s.LinkLoginAsync(p, info));
        Assert.False(taken.Succeeded);
        Assert.Contains("уже привязан", taken.Errors.Single().Value);
    }

    [Fact]
    public async Task Чужой_способ_входа_отвязать_нельзя()
    {
        var key = $"g-{Guid.NewGuid():N}";
        await CreateUserAsync(externalKey: key);
        var (other, _) = await CreateUserAsync();
        Assert.False((await AsUserAsync(other, (s, p) => s.RemoveLoginAsync(p, "Google", key))).Succeeded);
    }
}
