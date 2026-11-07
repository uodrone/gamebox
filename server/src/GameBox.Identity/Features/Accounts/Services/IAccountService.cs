using System.Security.Claims;
using GameBox.Identity.Features.Accounts.Dtos;
using Microsoft.AspNetCore.Identity;

namespace GameBox.Identity.Features.Accounts.Services;

/// <summary>
/// Сценарии аккаунта. Ссылки в письмах строит слой страниц (он знает маршруты), поэтому сервис получает
/// функцию «пользователь + одноразовый код → ссылка».
/// </summary>
public interface IAccountService
{
    Task<AccountResult> RegisterAsync(RegisterRequest request, Func<string, string, string> confirmLink, string loginLink, CancellationToken ct);

    Task<bool> ConfirmEmailAsync(string userId, string code);

    Task<LoginOutcome> LoginAsync(LoginRequest request);

    Task ForgotPasswordAsync(ForgotPasswordRequest request, Func<string, string> resetLink, CancellationToken ct);

    Task<AccountResult> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct);

    Task<ExternalLoginOutcome> ExternalLoginAsync(ExternalLoginInfo info);

    Task<AccountResult> CompleteExternalRegistrationAsync(ExternalLoginInfo info, ExternalRegisterRequest request);

    Task<AccountResult> DeleteAsync(ClaimsPrincipal principal, DeleteAccountRequest request, CancellationToken ct);

    Task LogoutAsync();
}
