using FluentValidation;
using GameBox.Identity.Features.Accounts.Dtos;
using GameBox.Identity.Features.Accounts.Entities;
using GameBox.Identity.Features.Accounts.Services;
using GameBox.Identity.Shared.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace GameBox.Identity.Pages.Account;

/// <summary>Удаление аккаунта по запросу пользователя (ТЗ 5).</summary>
[Authorize]
[EnableRateLimiting(AccountRateLimits.Account)]
public sealed class DeleteModel(IAccountService accounts, IValidator<DeleteAccountRequest> validator, UserManager<ApplicationUser> users) : PageModel
{
    [BindProperty]
    public DeleteAccountRequest Input { get; set; } = new();

    public bool HasPassword { get; private set; }

    public async Task OnGetAsync()
    {
        HasPassword = await users.GetUserAsync(User) is { } user && await users.HasPasswordAsync(user);
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        await OnGetAsync();
        if (!(await validator.ValidateAsync(Input, ct)).AddTo(ModelState)) return Page();
        var result = await accounts.DeleteAsync(User, Input, ct);
        if (!result.Succeeded)
        {
            result.AddTo(ModelState);
            return Page();
        }
        return RedirectToPage("/Account/Notice", new { kind = NoticeModel.AccountDeleted });
    }
}
