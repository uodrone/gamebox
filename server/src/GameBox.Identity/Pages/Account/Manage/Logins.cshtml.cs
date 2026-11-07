using GameBox.Identity.Features.Accounts;
using GameBox.Identity.Features.Accounts.Entities;
using GameBox.Identity.Features.Accounts.Services;
using GameBox.Identity.Shared.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace GameBox.Identity.Pages.Account.Manage;

/// <summary>Привязка и отвязка внешних способов входа (Google) к уже вошедшему аккаунту.</summary>
[Authorize]
[EnableRateLimiting(AccountRateLimits.Account)]
public sealed class LoginsModel(
    IAccountSettingsService settings,
    SignInManager<ApplicationUser> signIn,
    UserManager<ApplicationUser> users,
    IConfiguration configuration) : PageModel
{
    public string? Error { get; private set; }

    [TempData]
    public string? Status { get; set; }

    public IActionResult OnGet() => RedirectToPage("/Index");

    public async Task<IActionResult> OnPostLinkAsync(string provider)
    {
        if (provider != "Google" || !AccountsFeature.GoogleEnabled(configuration)) return RedirectToPage("/Index");
        // внешний cookie от прошлых попыток не должен подмешаться к привязке
        await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
        var callback = Url.Page("/Account/Manage/Logins", "LinkCallback");
        var properties = signIn.ConfigureExternalAuthenticationProperties(provider, callback, users.GetUserId(User));
        return new ChallengeResult(provider, properties);
    }

    public async Task<IActionResult> OnGetLinkCallbackAsync(string? remoteError)
    {
        if (remoteError is not null)
        {
            Error = "Провайдер отклонил вход. Попробуйте ещё раз.";
            return Page();
        }
        // информация о входе привязана к текущему пользователю (xsrf-проверка по его id)
        var info = await signIn.GetExternalLoginInfoAsync(users.GetUserId(User));
        if (info is null)
        {
            Error = "Не удалось получить данные от провайдера.";
            return Page();
        }
        var result = await settings.LinkLoginAsync(User, info);
        await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
        if (!result.Succeeded)
        {
            Error = string.Join(" ", result.Errors.Select(e => e.Value));
            return Page();
        }
        Status = $"{info.ProviderDisplayName ?? info.LoginProvider} привязан: теперь можно входить и через него.";
        return RedirectToPage("/Index");
    }

    public async Task<IActionResult> OnPostRemoveAsync(string provider, string providerKey)
    {
        var result = await settings.RemoveLoginAsync(User, provider, providerKey);
        if (!result.Succeeded)
        {
            Error = string.Join(" ", result.Errors.Select(e => e.Value));
            return Page();
        }
        Status = "Способ входа отвязан.";
        return RedirectToPage("/Index");
    }
}
