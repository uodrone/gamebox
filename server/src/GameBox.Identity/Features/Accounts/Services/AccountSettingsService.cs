using System.Security.Claims;
using GameBox.Identity.Features.Accounts.Dtos;
using GameBox.Identity.Features.Accounts.Entities;
using GameBox.Identity.Features.Accounts.Mappers;
using GameBox.Identity.Features.Email.Services;
using GameBox.Identity.Features.Tokens.Services;
using Microsoft.AspNetCore.Identity;

namespace GameBox.Identity.Features.Accounts.Services;

public sealed class AccountSettingsService(
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signIn,
    IMailSender mail,
    AccountMailComposer letters,
    NickPolicy nicks,
    ISessionRevoker sessions,
    ILogger<AccountSettingsService> logger) : IAccountSettingsService
{
    private const string NotSignedIn = "Войдите в аккаунт";

    public async Task<AccountProfile?> GetProfileAsync(ClaimsPrincipal principal)
    {
        if (await users.GetUserAsync(principal) is not { } user) return null;
        return AccountProfileMapper.ToProfile(user, await users.HasPasswordAsync(user), await users.GetLoginsAsync(user));
    }

    public async Task<AccountResult> ChangeNickAsync(ClaimsPrincipal principal, ChangeNickRequest request)
    {
        if (await users.GetUserAsync(principal) is not { } user) return AccountResult.Fail("", NotSignedIn);
        if (nicks.Clean(request.Nick) is not { } nick) return AccountResult.Fail(nameof(ChangeNickRequest.Nick), "Такой ник использовать нельзя");
        user.Nick = nick;
        var updated = await users.UpdateAsync(user);
        // новый ник попадёт в токены игры при ближайшем обновлении (refresh) — не позже чем через 15 минут
        return updated.Succeeded ? AccountResult.Success : AccountResult.Fail(updated.Errors.Select(e => KeyValuePair.Create("", e.Description)));
    }

    public async Task<AccountResult> ChangePasswordAsync(ClaimsPrincipal principal, ChangePasswordRequest request, CancellationToken ct)
    {
        if (await users.GetUserAsync(principal) is not { } user) return AccountResult.Fail("", NotSignedIn);
        var hadPassword = await users.HasPasswordAsync(user);
        if (hadPassword && string.IsNullOrEmpty(request.CurrentPassword))
        {
            return AccountResult.Fail(nameof(ChangePasswordRequest.CurrentPassword), "Введите текущий пароль");
        }
        var result = hadPassword
            ? await users.ChangePasswordAsync(user, request.CurrentPassword, request.Password)
            : await users.AddPasswordAsync(user, request.Password);
        if (!result.Succeeded) return AccountResult.Fail(result.Errors.Select(MapPasswordError));

        // как и при сбросе: сессии на других устройствах (refresh-токены) завершаются, текущий вход остаётся
        await sessions.RevokeAllAsync(user.Id, ct);
        await signIn.RefreshSignInAsync(user);
        if (user.Email is not null) await mail.SendAsync(letters.PasswordChanged(user.Email), ct);
        logger.LogInformation("Пользователь {UserId} {Action} пароль", user.Id, hadPassword ? "сменил" : "установил");
        return AccountResult.Success;
    }

    public async Task<AccountResult> LinkLoginAsync(ClaimsPrincipal principal, ExternalLoginInfo info)
    {
        if (await users.GetUserAsync(principal) is not { } user) return AccountResult.Fail("", NotSignedIn);
        var linked = await users.AddLoginAsync(user, info);
        if (!linked.Succeeded)
        {
            return AccountResult.Fail("", linked.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.LoginAlreadyAssociated))
                ? $"Этот аккаунт {info.ProviderDisplayName ?? info.LoginProvider} уже привязан к другому пользователю GameBox"
                : linked.Errors.First().Description);
        }
        await signIn.RefreshSignInAsync(user);
        logger.LogInformation("Пользователь {UserId} привязал вход {Provider}", user.Id, info.LoginProvider);
        return AccountResult.Success;
    }

    public async Task<AccountResult> RemoveLoginAsync(ClaimsPrincipal principal, string provider, string providerKey)
    {
        if (await users.GetUserAsync(principal) is not { } user) return AccountResult.Fail("", NotSignedIn);
        var profile = AccountProfileMapper.ToProfile(user, await users.HasPasswordAsync(user), await users.GetLoginsAsync(user));
        if (!profile.Logins.Any(l => l.Provider == provider && l.ProviderKey == providerKey)) return AccountResult.Fail("", "Такой способ входа не привязан");
        if (!profile.CanRemoveLogin) return AccountResult.Fail("", "Это единственный способ входа. Сначала задайте пароль.");
        var removed = await users.RemoveLoginAsync(user, provider, providerKey);
        if (!removed.Succeeded) return AccountResult.Fail(removed.Errors.Select(e => KeyValuePair.Create("", e.Description)));
        await signIn.RefreshSignInAsync(user);
        logger.LogInformation("Пользователь {UserId} отвязал вход {Provider}", user.Id, provider);
        return AccountResult.Success;
    }

    private static KeyValuePair<string, string> MapPasswordError(IdentityError e) =>
        new(e.Code == nameof(IdentityErrorDescriber.PasswordMismatch) ? nameof(ChangePasswordRequest.CurrentPassword)
            : e.Code.StartsWith("Password", StringComparison.Ordinal) ? nameof(ChangePasswordRequest.Password)
            : "", e.Description);
}
