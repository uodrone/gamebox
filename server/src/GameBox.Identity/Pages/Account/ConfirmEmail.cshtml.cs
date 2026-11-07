using GameBox.Identity.Features.Accounts.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace GameBox.Identity.Pages.Account;

public sealed class ConfirmEmailModel(IAccountService accounts) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    public bool Confirmed { get; private set; }

    public async Task OnGetAsync(string? userId, string? code)
    {
        Confirmed = !string.IsNullOrEmpty(userId) && !string.IsNullOrEmpty(code) && await accounts.ConfirmEmailAsync(userId, code);
    }
}
