using GameBox.Server.Shared.Options;
using Microsoft.Extensions.Options;
using FluentValidation;
using GameBox.Server.Features.Auth.Dtos;
using GameBox.Server.Features.Auth.Services;
using GameBox.Server.Features.Auth.Validators;
using GameBox.Server.Shared.Security;

namespace GameBox.Server.Features.Auth;

public static class AuthFeature
{
    public static IServiceCollection AddAuthFeature(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<JwtSigner>();
        services.AddSingleton(sp => new NickFilter(sp.GetRequiredService<IOptions<GameBoxOptions>>().Value.BlockedNickWords));
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentPlayer, CurrentPlayer>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddSingleton<IValidator<GuestLoginRequest>, GuestLoginRequestValidator>();
        services.AddSingleton<IValidator<DevLoginRequest>, DevLoginRequestValidator>();
        services.AddPlayerAuthentication(configuration);
        services.AddAuthorization(o => o.AddServicePolicies(!string.IsNullOrEmpty(configuration["GameBox:IdentityAuthority"])));
        return services;
    }
}
