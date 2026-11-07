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

    private MimeMessage Compose(string to, string subject, string greeting, string text, string action, string link, string footer)
    {
        var o = options.Value;
        var message = new MimeMessage { Subject = subject };
        message.From.Add(new MailboxAddress(o.FromName, o.FromAddress));
        message.To.Add(MailboxAddress.Parse(to));
        var href = WebUtility.HtmlEncode(link);
        var body = new BodyBuilder
        {
            TextBody = $"{greeting}\n\n{text}\n{link}\n\n{footer}\n",
            HtmlBody = $"<p>{WebUtility.HtmlEncode(greeting)}</p><p>{WebUtility.HtmlEncode(text)}</p>" +
                       $"<p><a href=\"{href}\">{WebUtility.HtmlEncode(action)}</a></p>" +
                       $"<p style=\"color:#4a6482\">{WebUtility.HtmlEncode(footer)}</p>",
        };
        message.Body = body.ToMessageBody();
        return message;
    }
}
