using System.Security.Claims;
using System.Text;
using GameBox.Identity.Features.Accounts.Dtos;
using GameBox.Identity.Features.Accounts.Entities;
using GameBox.Identity.Features.Email.Services;
using GameBox.Identity.Features.Erasure.Services;
using GameBox.Identity.Features.Tokens.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;

namespace GameBox.Identity.Features.Accounts.Services;

public sealed class AccountService(
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signIn,
    IMailSender mail,
    AccountMailComposer letters,
    NickPolicy nicks,
    ISessionRevoker sessions,
    IErasureQueue erasures,
    TimeProvider time,
    ILogger<AccountService> logger) : IAccountService
{
    /// <summary>Версия политики обработки персональных данных, с которой соглашается пользователь.</summary>
    public const string ConsentVersion = "2026-11";

    public async Task<AccountResult> RegisterAsync(RegisterRequest request, Func<string, string, string> confirmLink, string loginLink, CancellationToken ct)
    {
        var email = request.Email.Trim();
        var existing = await users.FindByEmailAsync(email);
        if (existing is not null)
        {
            // одинаковый ответ, есть адрес или нет; владельцу адреса — подсказка в письме
            await mail.SendAsync(letters.AlreadyRegistered(email, loginLink), ct);
            return AccountResult.Success;
        }

        var now = time.GetUtcNow();
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            Nick = nicks.Clean(request.Nick) ?? nicks.Generate(),
            CreatedAt = now,
            ConsentGivenAt = now,
            ConsentVersion = ConsentVersion,
        };
        var created = await users.CreateAsync(user, request.Password);
        if (!created.Succeeded) return AccountResult.Fail(created.Errors.Select(MapError));

        var code = Encode(await users.GenerateEmailConfirmationTokenAsync(user));
        await mail.SendAsync(letters.ConfirmEmail(email, user.Nick, confirmLink(user.Id, code)), ct);
        logger.LogInformation("Зарегистрирован пользователь {UserId}", user.Id);
        return AccountResult.Success;
    }

    public async Task<bool> ConfirmEmailAsync(string userId, string code)
    {
        var user = await users.FindByIdAsync(userId);
        if (user is null || Decode(code) is not { } token) return false;
        return (await users.ConfirmEmailAsync(user, token)).Succeeded;
    }

    public async Task<LoginOutcome> LoginAsync(LoginRequest request)
    {
        var user = await users.FindByEmailAsync(request.Email.Trim());
        if (user is null) return LoginOutcome.InvalidCredentials;
        var result = await signIn.PasswordSignInAsync(user, request.Password, isPersistent: false, lockoutOnFailure: true);
        if (result.Succeeded) return LoginOutcome.Success;
        if (result.IsLockedOut) return LoginOutcome.LockedOut;
        return result.IsNotAllowed ? LoginOutcome.EmailNotConfirmed : LoginOutcome.InvalidCredentials;
    }

    public async Task ForgotPasswordAsync(ForgotPasswordRequest request, Func<string, string> resetLink, CancellationToken ct)
    {
        var user = await users.FindByEmailAsync(request.Email.Trim());
        if (user is null || !await users.IsEmailConfirmedAsync(user)) return; // ответ одинаковый для любого адреса
        var code = Encode(await users.GeneratePasswordResetTokenAsync(user));
        await mail.SendAsync(letters.ResetPassword(user.Email!, resetLink(code)), ct);
    }

    public async Task<AccountResult> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct)
    {
        var user = await users.FindByEmailAsync(request.Email.Trim());
        if (user is null || Decode(request.Code) is not { } token) return AccountResult.Fail("", "Ссылка недействительна или устарела");
        var result = await users.ResetPasswordAsync(user, token, request.Password);
        if (!result.Succeeded) return AccountResult.Fail(result.Errors.Select(MapError));
        await users.ResetAccessFailedCountAsync(user);
        await users.SetLockoutEndDateAsync(user, null);
        // после сброса пароля завершаются все активные сессии: refresh-токены и авторизации отзываются
        await sessions.RevokeAllAsync(user.Id, ct);
        logger.LogInformation("Пароль пользователя {UserId} сброшен, сессии завершены", user.Id);
        return AccountResult.Success;
    }

    public async Task<ExternalLoginOutcome> ExternalLoginAsync(ExternalLoginInfo info)
    {
        var result = await signIn.ExternalLoginSignInAsync(info.LoginProvider, info.ProviderKey, isPersistent: false, bypassTwoFactor: true);
        if (result.Succeeded) return new ExternalLoginOutcome(true, false, null, null);
        if (result.IsLockedOut) return new ExternalLoginOutcome(false, false, null, "Аккаунт временно заблокирован");

        // тот же подтверждённый адрес уже зарегистрирован — привязываем способ входа к нему
        var email = info.Principal.FindFirstValue(ClaimTypes.Email);
        if (!string.IsNullOrEmpty(email) && await users.FindByEmailAsync(email) is { } existing)
        {
            var linked = await users.AddLoginAsync(existing, info);
            if (!linked.Succeeded) return new ExternalLoginOutcome(false, false, null, linked.Errors.First().Description);
            if (!existing.EmailConfirmed)
            {
                existing.EmailConfirmed = true; // провайдер подтвердил владение адресом
                await users.UpdateAsync(existing);
            }
            await signIn.SignInAsync(existing, isPersistent: false);
            return new ExternalLoginOutcome(true, false, null, null);
        }
        return new ExternalLoginOutcome(false, true, nicks.Clean(info.Principal.FindFirstValue(ClaimTypes.GivenName)) ?? nicks.Generate(), null);
    }

    public async Task<AccountResult> CompleteExternalRegistrationAsync(ExternalLoginInfo info, ExternalRegisterRequest request)
    {
        var email = info.Principal.FindFirstValue(ClaimTypes.Email);
        var now = time.GetUtcNow();
        var user = new ApplicationUser
        {
            UserName = email ?? $"{info.LoginProvider}-{info.ProviderKey}",
            Email = email,
            EmailConfirmed = email is not null,
            Nick = nicks.Clean(request.Nick) ?? nicks.Generate(),
            CreatedAt = now,
            ConsentGivenAt = now,
            ConsentVersion = ConsentVersion,
        };
        var created = await users.CreateAsync(user);
        if (!created.Succeeded) return AccountResult.Fail(created.Errors.Select(MapError));
        var linked = await users.AddLoginAsync(user, info);
        if (!linked.Succeeded) return AccountResult.Fail(linked.Errors.Select(MapError));
        await signIn.SignInAsync(user, isPersistent: false);
        return AccountResult.Success;
    }

    public async Task<AccountResult> DeleteAsync(ClaimsPrincipal principal, DeleteAccountRequest request, CancellationToken ct)
    {
        var user = await users.GetUserAsync(principal);
        if (user is null) return AccountResult.Fail("", "Войдите, чтобы удалить аккаунт");
        var confirmed = await users.HasPasswordAsync(user)
            ? await users.CheckPasswordAsync(user, request.Confirmation)
            : string.Equals(request.Confirmation.Trim(), user.Email, StringComparison.OrdinalIgnoreCase);
        if (!confirmed) return AccountResult.Fail(nameof(DeleteAccountRequest.Confirmation), "Подтверждение не совпало");
        await sessions.RevokeAllAsync(user.Id, ct);
        // задание на удаление данных в GameBox сохраняется тем же SaveChanges, что и удаление пользователя
        erasures.Enqueue(user.Id);
        var deleted = await users.DeleteAsync(user);
        if (!deleted.Succeeded) return AccountResult.Fail(deleted.Errors.Select(MapError));
        await signIn.SignOutAsync();
        logger.LogInformation("Аккаунт {UserId} удалён по запросу пользователя", user.Id);
        return AccountResult.Success;
    }

    public Task LogoutAsync() => signIn.SignOutAsync();

    private static KeyValuePair<string, string> MapError(IdentityError e) =>
        new(e.Code.StartsWith("Password", StringComparison.Ordinal) ? nameof(RegisterRequest.Password)
            : e.Code.Contains("Email", StringComparison.Ordinal) || e.Code.Contains("UserName", StringComparison.Ordinal) ? nameof(RegisterRequest.Email)
            : "", e.Description);

    private static string Encode(string token) => WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));

    private static string? Decode(string code)
    {
        try
        {
            return Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code));
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
