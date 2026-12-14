using GameBox.Server.Shared.Options;
using Microsoft.Extensions.Options;
using FluentValidation;
using GameBox.Server.Features.Auth.Dtos;
using GameBox.Server.Features.Auth.Services;
using GameBox.Server.Features.Auth.Validators;
using GameBox.Server.Shared.Security;

namespace GameBox.Server.Features.Auth;

/// <summary>Гостевой вход: токен HS256 собственной выдачи, один гость на браузер.</summary>
public static class AuthFeature
{
    public static IServiceCollection AddAuthFeature(this IServiceCollection services)
    {
        services.AddSingleton<JwtSigner>();
        services.AddSingleton(sp => new NickFilter(sp.GetRequiredService<IOptions<GameBoxOptions>>().Value.BlockedNickWords));
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentPlayer, CurrentPlayer>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddSingleton<IValidator<GuestLoginRequest>, GuestLoginRequestValidator>();
        services.AddPlayerAuthentication();
        services.AddAuthorization();
        return services;
    }
}
