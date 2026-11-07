namespace GameBox.Identity.Features.Email.Services;

/// <summary>Отправка писем (секция "Email"). Pickup — письма пишутся файлами .eml в папку (разработка), Smtp — настоящий сервер или Mailpit.</summary>
public sealed class EmailOptions
{
    public const string Section = "Email";

    public string Mode { get; set; } = "Pickup";

    public string PickupDirectory { get; set; } = "mail";

    public string Host { get; set; } = "localhost";

    public int Port { get; set; } = 1025;

    public bool UseStartTls { get; set; }

    public string? User { get; set; }

    public string? Password { get; set; }

    public string FromAddress { get; set; } = "no-reply@gamebox.local";

    public string FromName { get; set; } = "GameBox";
}
