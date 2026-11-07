using FluentValidation;
using GameBox.Identity.Features.Accounts.Dtos;
using GameBox.Identity.Features.Accounts.Services;
using GameBox.Identity.Shared.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace GameBox.Identity.Pages.Account.Manage;

/// <summary>Смена пароля, а для аккаунта через Google — первый пароль.</summary>
[Authorize]
[EnableRateLimiting(AccountRateLimits.Account)]
public sealed class PasswordModel(IAccountSettingsService settings, IValidator<ChangePasswordRequest> validator) : PageModel
{
    [BindProperty]
    public ChangePasswordRequest Input { get; set; } = new();

    public bool HasPassword { get; private set; }

    [TempData]
    public string? Status { get; set; }

    public async Task<IActionResult> OnGetAsync()
    {
        if (await settings.GetProfileAsync(User) is not { } profile) return RedirectToPage("/Account/Login");
        HasPassword = profile.HasPassword;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        HasPassword = (await settings.GetProfileAsync(User))?.HasPassword ?? false;
        if (!(await validator.ValidateAsync(Input, ct)).AddTo(ModelState)) return Page();
        var result = await settings.ChangePasswordAsync(User, Input, ct);
        if (!result.Succeeded)
        {
            result.AddTo(ModelState);
            return Page();
        }
        Status = HasPassword
            ? "Пароль изменён. Входы на других устройствах завершены."
            : "Пароль задан: теперь можно входить и по почте с паролем.";
        return RedirectToPage("/Index");
    }
}
