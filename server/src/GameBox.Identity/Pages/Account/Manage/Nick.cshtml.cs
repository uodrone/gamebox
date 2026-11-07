using FluentValidation;
using GameBox.Identity.Features.Accounts.Dtos;
using GameBox.Identity.Features.Accounts.Services;
using GameBox.Identity.Shared.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace GameBox.Identity.Pages.Account.Manage;

/// <summary>Смена ника. В играх новый ник появится после ближайшего обновления токена.</summary>
[Authorize]
[EnableRateLimiting(AccountRateLimits.Account)]
public sealed class NickModel(IAccountSettingsService settings, IValidator<ChangeNickRequest> validator) : PageModel
{
    [BindProperty]
    public ChangeNickRequest Input { get; set; } = new();

    [TempData]
    public string? Status { get; set; }

    public async Task<IActionResult> OnGetAsync()
    {
        if (await settings.GetProfileAsync(User) is not { } profile) return RedirectToPage("/Account/Login");
        Input.Nick = profile.Nick;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (!(await validator.ValidateAsync(Input, ct)).AddTo(ModelState)) return Page();
        var result = await settings.ChangeNickAsync(User, Input);
        if (!result.Succeeded)
        {
            result.AddTo(ModelState);
            return Page();
        }
        Status = "Ник изменён. В играх он обновится в течение 15 минут.";
        return RedirectToPage("/Index");
    }
}
