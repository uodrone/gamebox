using MimeKit;

namespace GameBox.Identity.Features.Email.Services;

/// <summary>Отправка письма (подтверждение адреса, сброс пароля).</summary>
public interface IMailSender
{
    Task SendAsync(MimeMessage message, CancellationToken ct);
}
