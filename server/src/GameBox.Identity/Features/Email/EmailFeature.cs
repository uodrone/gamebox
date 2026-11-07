using GameBox.Identity.Features.Email.Services;

namespace GameBox.Identity.Features.Email;

public static class EmailFeature
{
    public static IServiceCollection AddEmailFeature(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(EmailOptions.Section);
        services.Configure<EmailOptions>(section);
        services.AddSingleton<AccountMailComposer>();
        if (string.Equals(section["Mode"], "Smtp", StringComparison.OrdinalIgnoreCase)) services.AddSingleton<IMailSender, SmtpMailSender>();
        else services.AddSingleton<IMailSender, PickupDirectoryMailSender>();
        return services;
    }
}
