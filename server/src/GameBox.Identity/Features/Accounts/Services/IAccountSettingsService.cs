using System.Security.Claims;
using GameBox.Identity.Features.Accounts.Dtos;
using Microsoft.AspNetCore.Identity;

namespace GameBox.Identity.Features.Accounts.Services;

/// <summary>Управление аккаунтом вошедшего пользователя: ник, пароль, привязанные способы входа.</summary>
public interface IAccountSettingsService
{
    Task<AccountProfile?> GetProfileAsync(ClaimsPrincipal principal);

    Task<AccountResult> ChangeNickAsync(ClaimsPrincipal principal, ChangeNickRequest request);

    Task<AccountResult> ChangePasswordAsync(ClaimsPrincipal principal, ChangePasswordRequest request, CancellationToken ct);

    Task<AccountResult> LinkLoginAsync(ClaimsPrincipal principal, ExternalLoginInfo info);

    Task<AccountResult> RemoveLoginAsync(ClaimsPrincipal principal, string provider, string providerKey);
}
