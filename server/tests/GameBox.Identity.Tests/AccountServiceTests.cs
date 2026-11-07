using System.Text.RegularExpressions;
using GameBox.Identity.Features.Accounts.Dtos;
using GameBox.Identity.Features.Accounts.Entities;
using GameBox.Identity.Features.Accounts.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace GameBox.Identity.Tests;

/// <summary>Сценарии аккаунта через сервис (как их вызывают страницы).</summary>
public sealed partial class AccountServiceTests(IdentityFactory factory) : IClassFixture<IdentityFactory>
{
    private const string Password = "Snow!Ball2026";

    private async Task<T> InScopeAsync<T>(Func<IServiceProvider, Task<T>> action)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        // SignInManager нужен HttpContext (cookie входа) — даём пустой
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        return await action(scope.ServiceProvider);
    }

    private static string Email() => $"user-{Guid.NewGuid():N}@example.test";

    private Task<AccountResult> RegisterAsync(string email, string password = Password, bool consent = true) =>
        InScopeAsync(sp => sp.GetRequiredService<IAccountService>().RegisterAsync(
            new RegisterRequest { Email = email, Nick = "Игрок", Password = password, ConfirmPassword = password, Consent = consent },
            (id, code) => $"http://localhost/Account/ConfirmEmail?userId={id}&code={code}",
            "http://localhost/Account/Login",
            default));

    private (string UserId, string Code) ConfirmLink(string email)
    {
        var body = factory.Mail.LastTo(email)!.TextBody ?? "";
        var m = LinkPattern().Match(body);
        Assert.True(m.Success, body);
        return (m.Groups[1].Value, m.Groups[2].Value);
    }

    private Task<LoginOutcome> LoginAsync(string email, string password) =>
        InScopeAsync(sp => sp.GetRequiredService<IAccountService>().LoginAsync(new LoginRequest { Email = email, Password = password }));

    [Fact]
    public async Task Регистрация_письмо_подтверждение_и_вход()
    {
        var email = Email();
        Assert.True((await RegisterAsync(email)).Succeeded);
        Assert.Equal(LoginOutcome.EmailNotConfirmed, await LoginAsync(email, Password));

        var (userId, code) = ConfirmLink(email);
        Assert.True(await InScopeAsync(sp => sp.GetRequiredService<IAccountService>().ConfirmEmailAsync(userId, code)));
        Assert.Equal(LoginOutcome.Success, await LoginAsync(email, Password));

        var user = await InScopeAsync(sp => sp.GetRequiredService<UserManager<ApplicationUser>>().FindByEmailAsync(email));
        Assert.Equal("Игрок", user!.Nick);
        Assert.Equal(AccountService.ConsentVersion, user.ConsentVersion);
    }

    [Fact]
    public async Task Повторная_регистрация_выглядит_так_же_но_аккаунт_не_создаётся()
    {
        var email = Email();
        await RegisterAsync(email);
        var before = factory.Mail.Sent.Count;
        Assert.True((await RegisterAsync(email)).Succeeded);
        Assert.Equal(before + 1, factory.Mail.Sent.Count);
        Assert.Contains("уже зарегистрированы", factory.Mail.LastTo(email)!.Subject);
    }

    [Theory]
    [InlineData("short1!A")]       // 8 символов — допустимо, проверка ниже на остальные
    [InlineData("alllowercase1!")]
    [InlineData("ALLUPPERCASE1!")]
    [InlineData("NoDigits!!")]
    [InlineData("NoSpecial123")]
    public async Task Политика_пароля(string password)
    {
        var result = await RegisterAsync(Email(), password);
        var valid = password == "short1!A";
        Assert.Equal(valid, result.Succeeded);
        if (!valid) Assert.Contains(result.Errors, e => e.Key == nameof(RegisterRequest.Password));
    }

    [Fact]
    public async Task Пароль_длиннее_128_символов_отклоняется()
    {
        var result = await RegisterAsync(Email(), "Aa1!" + new string('x', 130));
        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task Блокировка_после_пяти_неудачных_попыток()
    {
        var email = Email();
        await RegisterAsync(email);
        var (userId, code) = ConfirmLink(email);
        await InScopeAsync(sp => sp.GetRequiredService<IAccountService>().ConfirmEmailAsync(userId, code));
        for (var i = 0; i < 5; i++) await LoginAsync(email, "Wrong!Pass1");
        Assert.Equal(LoginOutcome.LockedOut, await LoginAsync(email, Password)); // даже верный пароль — до конца блокировки
    }

    [Fact]
    public async Task Неверная_почта_и_неверный_пароль_неотличимы()
    {
        var email = Email();
        await RegisterAsync(email);
        var (userId, code) = ConfirmLink(email);
        await InScopeAsync(sp => sp.GetRequiredService<IAccountService>().ConfirmEmailAsync(userId, code));
        Assert.Equal(LoginOutcome.InvalidCredentials, await LoginAsync(email, "Wrong!Pass1"));
        Assert.Equal(LoginOutcome.InvalidCredentials, await LoginAsync(Email(), "Wrong!Pass1"));
    }

    [Fact]
    public async Task Сброс_пароля_только_для_подтверждённого_адреса_и_работает_один_раз()
    {
        var email = Email();
        await RegisterAsync(email);
        var (userId, code) = ConfirmLink(email);
        await InScopeAsync(sp => sp.GetRequiredService<IAccountService>().ConfirmEmailAsync(userId, code));

        var before = factory.Mail.Sent.Count;
        await InScopeAsync(async sp =>
        {
            await sp.GetRequiredService<IAccountService>().ForgotPasswordAsync(new ForgotPasswordRequest { Email = Email() }, c => c, default);
            return true;
        });
        Assert.Equal(before, factory.Mail.Sent.Count); // неизвестный адрес — писем нет, ответ тот же

        string? resetCode = null;
        await InScopeAsync(async sp =>
        {
            await sp.GetRequiredService<IAccountService>().ForgotPasswordAsync(new ForgotPasswordRequest { Email = email }, c => resetCode = c, default);
            return true;
        });
        Assert.NotNull(resetCode);
        var reset = new ResetPasswordRequest { Email = email, Code = resetCode!, Password = "Ice!Fort2027", ConfirmPassword = "Ice!Fort2027" };
        Assert.True((await InScopeAsync(sp => sp.GetRequiredService<IAccountService>().ResetPasswordAsync(reset, default))).Succeeded);
        Assert.False((await InScopeAsync(sp => sp.GetRequiredService<IAccountService>().ResetPasswordAsync(reset, default))).Succeeded);
        Assert.Equal(LoginOutcome.Success, await LoginAsync(email, "Ice!Fort2027"));
        Assert.Equal(LoginOutcome.InvalidCredentials, await LoginAsync(email, Password));
    }

    [Theory]
    [InlineData("Снежок", "Снежок")]
    [InlineData("  Ёж   Колючий ", "Ёж Колючий")]
    [InlineData("a", null)]
    [InlineData("<b>", null)]
    [InlineData("СуКа", null)]
    public void Ники_фильтруются(string input, string? expected) => Assert.Equal(expected, new NickPolicy().Clean(input));

    [GeneratedRegex(@"userId=([^&\s]+)&code=([^&\s]+)")]
    private static partial Regex LinkPattern();
}
