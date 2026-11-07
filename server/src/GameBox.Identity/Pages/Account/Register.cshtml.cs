using FluentValidation;
using GameBox.Identity.Features.Accounts.Dtos;
using GameBox.Identity.Features.Accounts.Services;
using GameBox.Identity.Shared.Options;
using GameBox.Identity.Shared.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace GameBox.Identity.Pages.Account;

[EnableRateLimiting(AccountRateLimits.Account)]
public sealed class RegisterModel(IAccountService accounts, IValidator<RegisterRequest> validator, IOptions<IdentityServiceOptions> options) : PageModel
{
    [BindProperty]
    public RegisterRequest Input { get; set; } = new();

    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    public string PrivacyPolicyUrl => options.Value.PrivacyPolicyUrl;

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (!(await validator.ValidateAsync(Input, ct)).AddTo(ModelState)) return Page();
        var loginLink = Url.Page("/Account/Login", null, new { returnUrl = ReturnUrl }, Request.Scheme)!;
        var result = await accounts.RegisterAsync(
            Input,
            (userId, code) => Url.Page("/Account/ConfirmEmail", null, new { userId, code, returnUrl = ReturnUrl }, Request.Scheme)!,
            loginLink,
            ct);
        if (!result.Succeeded)
        {
            result.AddTo(ModelState);
            return Page();
        }
        return RedirectToPage("/Account/Notice", new { kind = NoticeModel.CheckEmail });
    }
}
