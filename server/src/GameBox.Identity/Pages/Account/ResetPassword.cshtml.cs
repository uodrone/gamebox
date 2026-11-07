using FluentValidation;
using GameBox.Identity.Features.Accounts.Dtos;
using GameBox.Identity.Features.Accounts.Services;
using GameBox.Identity.Shared.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace GameBox.Identity.Pages.Account;

[EnableRateLimiting(AccountRateLimits.Account)]
public sealed class ResetPasswordModel(IAccountService accounts, IValidator<ResetPasswordRequest> validator) : PageModel
{
    [BindProperty]
    public ResetPasswordRequest Input { get; set; } = new();

    public void OnGet(string? code, string? email)
    {
        Input.Code = code ?? "";
        Input.Email = email ?? "";
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (!(await validator.ValidateAsync(Input, ct)).AddTo(ModelState)) return Page();
        var result = await accounts.ResetPasswordAsync(Input, ct);
        if (!result.Succeeded)
        {
            result.AddTo(ModelState);
            return Page();
        }
        return RedirectToPage("/Account/Notice", new { kind = NoticeModel.PasswordChanged });
    }
}
