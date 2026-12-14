using Microsoft.AspNetCore.Authentication;

namespace GameBox.Server.Shared.Security;

/// <summary>Аутентификация игрока: гостевой токен HS256 собственной выдачи (проверяет GameBoxAuthenticationHandler).</summary>
public static class PlayerAuthenticationSchemes
{
    public static AuthenticationBuilder AddPlayerAuthentication(this IServiceCollection services) =>
        services.AddAuthentication(GameBoxAuthenticationHandler.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, GameBoxAuthenticationHandler>(GameBoxAuthenticationHandler.SchemeName, null);
}
