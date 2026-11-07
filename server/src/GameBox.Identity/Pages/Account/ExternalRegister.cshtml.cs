using FluentValidation;
using GameBox.Identity.Features.Accounts.Dtos;
using GameBox.Identity.Features.Accounts.Entities;
using GameBox.Identity.Features.Accounts.Services;
using GameBox.Identity.Shared.Options;
using GameBox.Identity.Shared.Web;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace GameBox.Identity.Pages.Account;

/// <summary>Новый игрок через Google: выбрать ник и дать согласие на обработку данных.</summary>
[EnableRateLimiting(AccountRateLimits.Account)]
public sealed class ExternalRegisterModel(
    SignInManager<ApplicationUser> signIn,
    IAccountService accounts,
    IValidator<ExternalRegisterRequest> validator,
    IOptions<IdentityServiceOptions> options) : PageModel
{
    [BindProperty]
    public ExternalRegisterRequest Input { get; set; } = new();

    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    public string PrivacyPolicyUrl => options.Value.PrivacyPolicyUrl;

    public async Task<IActionResult> OnGetAsync(string? nick)
    {
        if (await signIn.GetExternalLoginInfoAsync() is null) return RedirectToPage("/Account/Login");
        Input.Nick = nick ?? "";
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var info = await signIn.GetExternalLoginInfoAsync();
        if (info is null) return RedirectToPage("/Account/Login");
        if (!(await validator.ValidateAsync(Input)).AddTo(ModelState)) return Page();
        var result = await accounts.CompleteExternalRegistrationAsync(info, Input);
        if (!result.Succeeded)
        {
            result.AddTo(ModelState);
            return Page();
        }
        return LocalRedirect(!string.IsNullOrEmpty(ReturnUrl) && Url.IsLocalUrl(ReturnUrl) ? ReturnUrl : "/");
    }
}
