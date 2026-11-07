using FluentValidation;
using GameBox.Identity.Features.Accounts.Dtos;
using GameBox.Identity.Features.Accounts.Services;
using GameBox.Identity.Shared.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace GameBox.Identity.Pages.Account;

[EnableRateLimiting(AccountRateLimits.Account)]
public sealed class ForgotPasswordModel(IAccountService accounts, IValidator<ForgotPasswordRequest> validator) : PageModel
{
    [BindProperty]
    public ForgotPasswordRequest Input { get; set; } = new();

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (!(await validator.ValidateAsync(Input, ct)).AddTo(ModelState)) return Page();
        var email = Input.Email.Trim();
        await accounts.ForgotPasswordAsync(Input,
            code => Url.Page("/Account/ResetPassword", null, new { code, email }, Request.Scheme)!, ct);
        // ответ одинаковый, существует адрес или нет (ТЗ 5)
        return RedirectToPage("/Account/Notice", new { kind = NoticeModel.ResetSent });
    }
}
