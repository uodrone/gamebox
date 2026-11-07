using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace GameBox.Identity.Pages.Account;

/// <summary>Информационные экраны после действий: «проверьте почту», «пароль изменён» и т. п.</summary>
public sealed class NoticeModel : PageModel
{
    public const string CheckEmail = "check-email";
    public const string ResetSent = "reset-sent";
    public const string PasswordChanged = "password-changed";
    public const string AccountDeleted = "account-deleted";

    [BindProperty(SupportsGet = true)]
    public string? Kind { get; set; }

    public (string Title, string Text) Message => Kind switch
    {
        CheckEmail => ("Проверьте почту", "Мы отправили письмо со ссылкой для подтверждения адреса. После подтверждения можно войти."),
        ResetSent => ("Проверьте почту", "Если такой адрес зарегистрирован, на него придёт письмо со ссылкой для сброса пароля."),
        PasswordChanged => ("Пароль изменён", "Все прежние сессии завершены. Войдите с новым паролем."),
        AccountDeleted => ("Аккаунт удалён", "Аккаунт и связанные с ним данные входа удалены."),
        _ => ("GameBox", ""),
    };

    public void OnGet()
    {
    }
}
