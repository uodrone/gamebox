using GameBox.Identity.Features.Accounts.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace GameBox.Identity.Pages;

/// <summary>Страница аккаунта: кто вошёл, выход и удаление.</summary>
public sealed class IndexModel(UserManager<ApplicationUser> users) : PageModel
{
    public ApplicationUser? CurrentUser { get; private set; }

    public async Task OnGetAsync()
    {
        CurrentUser = User.Identity?.IsAuthenticated == true ? await users.GetUserAsync(User) : null;
    }
}
