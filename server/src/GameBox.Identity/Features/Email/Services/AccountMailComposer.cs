using System.Net;
using Microsoft.Extensions.Options;
using MimeKit;

namespace GameBox.Identity.Features.Email.Services;

/// <summary>Письма аккаунта: подтверждение адреса и сброс пароля (одноразовая ссылка с ограниченным сроком).</summary>
public sealed class AccountMailComposer(IOptions<EmailOptions> options)
{
    public MimeMessage ConfirmEmail(string to, string nick, string link) =>
        Compose(to, "Подтвердите адрес почты — GameBox",
            $"Здравствуйте, {nick}!",
            "Чтобы завершить регистрацию в GameBox, подтвердите адрес почты:",
            "Подтвердить адрес", link,
            "Если вы не регистрировались, просто проигнорируйте это письмо.");

    /// <summary>Повторная регистрация на тот же адрес: ответ на странице одинаковый, а владельцу адреса приходит подсказка.</summary>
    public MimeMessage AlreadyRegistered(string to, string loginLink) =>
        Compose(to, "Вы уже зарегистрированы — GameBox",
            "Здравствуйте!",
            "Кто-то (возможно, вы) пытался зарегистрироваться в GameBox на этот адрес, но аккаунт уже есть. Войдите или восстановите пароль:",
            "Войти", loginLink,
            "Если это были не вы, ничего делать не нужно.");

    public MimeMessage ResetPassword(string to, string link) =>
        Compose(to, "Сброс пароля — GameBox",
            "Здравствуйте!",
            "Мы получили запрос на сброс пароля. Ссылка действует ограниченное время и сработает один раз:",
            "Задать новый пароль", link,
            "Если вы не запрашивали сброс, ничего делать не нужно: пароль останется прежним.");

    /// <summary>Уведомление о смене пароля: если это сделал не владелец, он узнает и восстановит доступ.</summary>
    public MimeMessage PasswordChanged(string to) =>
        Compose(to, "Пароль изменён — GameBox",
            "Здравствуйте!",
            "Пароль вашего аккаунта GameBox только что изменён, сессии на других устройствах завершены.",
            null, null,
            "Если это были не вы, восстановите доступ через «Забыли пароль?» на странице входа.");

    private MimeMessage Compose(string to, string subject, string greeting, string text, string? action, string? link, string footer)
    {
        var o = options.Value;
        var message = new MimeMessage { Subject = subject };
        message.From.Add(new MailboxAddress(o.FromName, o.FromAddress));
        message.To.Add(MailboxAddress.Parse(to));
        var button = link is null ? "" : $"<p><a href=\"{WebUtility.HtmlEncode(link)}\">{WebUtility.HtmlEncode(action)}</a></p>";
        var body = new BodyBuilder
        {
            TextBody = link is null ? $"{greeting}\n\n{text}\n\n{footer}\n" : $"{greeting}\n\n{text}\n{link}\n\n{footer}\n",
            HtmlBody = $"<p>{WebUtility.HtmlEncode(greeting)}</p><p>{WebUtility.HtmlEncode(text)}</p>" +
                       button +
                       $"<p style=\"color:#4a6482\">{WebUtility.HtmlEncode(footer)}</p>",
        };
        message.Body = body.ToMessageBody();
        return message;
    }
}
