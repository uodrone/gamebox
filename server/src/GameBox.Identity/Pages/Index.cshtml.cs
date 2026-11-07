using GameBox.Identity.Features.Accounts;
using GameBox.Identity.Features.Accounts.Dtos;
using GameBox.Identity.Features.Accounts.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace GameBox.Identity.Pages;

/// <summary>Страница аккаунта: ник, почта, способы входа, выход и удаление.</summary>
public sealed class IndexModel(IAccountSettingsService settings, IConfiguration configuration) : PageModel
{
    public AccountProfile? Profile { get; private set; }

    /// <summary>Итог последнего действия на страницах управления («Ник изменён» и т. п.).</summary>
    [TempData]
    public string? Status { get; set; }

    public bool GoogleEnabled => AccountsFeature.GoogleEnabled(configuration);

    public bool GoogleLinked => Profile?.Logins.Any(l => l.Provider == "Google") == true;

    public async Task OnGetAsync()
    {
        Profile = User.Identity?.IsAuthenticated == true ? await settings.GetProfileAsync(User) : null;
    }
}
