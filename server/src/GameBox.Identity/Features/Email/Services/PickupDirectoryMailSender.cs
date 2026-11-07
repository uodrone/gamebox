using Microsoft.Extensions.Options;
using MimeKit;

namespace GameBox.Identity.Features.Email.Services;

/// <summary>Разработка без почтового сервера: письмо сохраняется файлом .eml, его можно открыть почтовым клиентом или браузером.</summary>
public sealed class PickupDirectoryMailSender(IOptions<EmailOptions> options, IHostEnvironment env, ILogger<PickupDirectoryMailSender> logger) : IMailSender
{
    public async Task SendAsync(MimeMessage message, CancellationToken ct)
    {
        var directory = Path.GetFullPath(Path.Combine(env.ContentRootPath, options.Value.PickupDirectory));
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, $"{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.eml");
        await message.WriteToAsync(path, ct);
        logger.LogInformation("Письмо «{Subject}» для {To} сохранено: {Path}", message.Subject, message.To, path);
    }
}
