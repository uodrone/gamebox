using GameBox.Identity.Features.Accounts.Entities;
using GameBox.Identity.Features.Accounts.Services;
using GameBox.Identity.Shared.Web;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace GameBox.Identity.Pages.Account;

/// <summary>Вход через внешнего провайдера (Google): переход к провайдеру и обработка возврата.</summary>
[EnableRateLimiting(AccountRateLimits.Account)]
public sealed class ExternalLoginModel(SignInManager<ApplicationUser> signIn, IAccountService accounts) : PageModel
{
    public string? Error { get; private set; }

    public IActionResult OnGet() => RedirectToPage("/Account/Login");

    public IActionResult OnPost(string provider, string? returnUrl)
    {
        var callback = Url.Page("/Account/ExternalLogin", "Callback", new { returnUrl });
        return new ChallengeResult(provider, signIn.ConfigureExternalAuthenticationProperties(provider, callback));
    }

    public async Task<IActionResult> OnGetCallbackAsync(string? returnUrl, string? remoteError)
    {
        if (remoteError is not null)
        {
            Error = "Провайдер отклонил вход. Попробуйте ещё раз.";
            return Page();
        }
        var info = await signIn.GetExternalLoginInfoAsync();
        if (info is null)
        {
            Error = "Не удалось получить данные от провайдера.";
            return Page();
        }
        var outcome = await accounts.ExternalLoginAsync(info);
        if (outcome.SignedIn) return LocalRedirect(!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) ? returnUrl : "/");
        if (outcome.NeedsRegistration) return RedirectToPage("/Account/ExternalRegister", new { returnUrl, nick = outcome.SuggestedNick });
        Error = outcome.Error;
        return Page();
    }
}
