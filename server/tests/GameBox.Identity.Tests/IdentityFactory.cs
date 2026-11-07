using GameBox.Identity.Features.Email.Services;
using GameBox.Identity.Features.Erasure.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace GameBox.Identity.Tests;

/// <summary>Identity на тестовом сервере: база в памяти, временные ключи, письма в памяти.</summary>
public sealed class IdentityFactory : WebApplicationFactory<Program>
{
    public CapturingMailSender Mail { get; } = new();

    public FakeGameBoxClient GameBox { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Identity:Issuer", "http://localhost/");
        builder.UseSetting("Identity:RedirectUris:0", "http://localhost:5080/auth/callback.html");
        builder.UseSetting("Identity:PostLogoutRedirectUris:0", "http://localhost:5080/auth/callback.html");
        builder.UseSetting("Identity:AllowedOrigins:0", "http://localhost:5080");
        builder.UseSetting("ConnectionStrings:Identity", "");
        builder.ConfigureTestServices(s =>
        {
            s.AddSingleton<IMailSender>(Mail);
            s.AddSingleton<IGameBoxClient>(GameBox);
        });
    }
}
