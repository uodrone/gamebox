using FluentValidation;
using GameBox.Identity.Features.Accounts;
using GameBox.Identity.Features.Accounts.Dtos;
using GameBox.Identity.Features.Accounts.Services;
using GameBox.Identity.Shared.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace GameBox.Identity.Pages.Account;

[EnableRateLimiting(AccountRateLimits.Account)]
public sealed class LoginModel(IAccountService accounts, IValidator<LoginRequest> validator, IConfiguration configuration) : PageModel
{
    [BindProperty]
    public LoginRequest Input { get; set; } = new();

    [BindProperty(SupportsGet = true)]
    public string? ReturnUrl { get; set; }

    public bool GoogleEnabled => AccountsFeature.GoogleEnabled(configuration);

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!(await validator.ValidateAsync(Input)).AddTo(ModelState)) return Page();
        switch (await accounts.LoginAsync(Input))
        {
            case LoginOutcome.Success:
                return LocalRedirect(SafeReturnUrl());
            case LoginOutcome.LockedOut:
                ModelState.AddModelError("", "Слишком много неудачных попыток. Попробуйте через 15 минут или восстановите пароль.");
                break;
            case LoginOutcome.EmailNotConfirmed:
                ModelState.AddModelError("", "Сначала подтвердите адрес почты: ссылка пришла в письме после регистрации.");
                break;
            default:
                ModelState.AddModelError("", "Неверная почта или пароль");
                break;
        }
        return Page();
    }

    private string SafeReturnUrl() => !string.IsNullOrEmpty(ReturnUrl) && Url.IsLocalUrl(ReturnUrl) ? ReturnUrl : "/";
}
