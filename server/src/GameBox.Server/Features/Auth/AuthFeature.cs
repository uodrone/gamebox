using FluentValidation;
using GameBox.Server.Features.Auth.Dtos;
using GameBox.Server.Features.Auth.Services;
using GameBox.Server.Features.Auth.Validators;
using GameBox.Server.Shared.Security;
using Microsoft.AspNetCore.Authentication;

namespace GameBox.Server.Features.Auth;

public static class AuthFeature
{
    public static IServiceCollection AddAuthFeature(this IServiceCollection services)
    {
        services.AddSingleton<JwtSigner>();
        services.AddSingleton<NickFilter>();
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentPlayer, CurrentPlayer>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddSingleton<IValidator<GuestLoginRequest>, GuestLoginRequestValidator>();
        services.AddSingleton<IValidator<DevLoginRequest>, DevLoginRequestValidator>();
        services.AddAuthentication(GameBoxAuthenticationHandler.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, GameBoxAuthenticationHandler>(GameBoxAuthenticationHandler.SchemeName, null);
        services.AddAuthorization();
        return services;
    }
}
