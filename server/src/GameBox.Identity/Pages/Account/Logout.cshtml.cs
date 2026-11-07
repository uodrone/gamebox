using GameBox.Identity.Features.Accounts.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace GameBox.Identity.Pages.Account;

public sealed class LogoutModel(IAccountService accounts) : PageModel
{
    public IActionResult OnGet() => Page();

    public async Task<IActionResult> OnPostAsync()
    {
        await accounts.LogoutAsync();
        return RedirectToPage("/Index");
    }
}
