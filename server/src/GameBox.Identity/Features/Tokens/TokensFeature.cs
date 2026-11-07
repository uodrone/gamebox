using System.Security.Cryptography;
using GameBox.Identity.Features.Clients.Services;
using GameBox.Identity.Features.Tokens.Services;
using GameBox.Identity.Shared.Options;
using GameBox.Identity.Shared.Persistence;
using Microsoft.IdentityModel.Tokens;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace GameBox.Identity.Features.Tokens;

/// <summary>OpenIddict: сервер OpenID Connect с JWT access-токенами (без шифрования — их проверяет сервер игр по JWKS).</summary>
public static class TokensFeature
{
    public static IServiceCollection AddTokensFeature(this IServiceCollection services, IConfiguration configuration, IHostEnvironment env)
    {
        var o = configuration.GetSection(IdentityServiceOptions.Section).Get<IdentityServiceOptions>() ?? new IdentityServiceOptions();
        services.AddScoped<PlayerPrincipalFactory>();
        services.AddScoped<ISessionRevoker, SessionRevoker>();
        services.AddScoped<ClientRegistrar>();

        services.AddOpenIddict()
            .AddCore(core => core.UseEntityFrameworkCore().UseDbContext<IdentityDb>())
            .AddServer(server =>
            {
                server.SetAuthorizationEndpointUris("connect/authorize")
                    .SetTokenEndpointUris("connect/token")
                    .SetEndSessionEndpointUris("connect/endsession")
                    // выход из игры отзывает refresh-токен этой вкладки (RFC 7009)
                    .SetRevocationEndpointUris("connect/revoke");
                server.AllowAuthorizationCodeFlow().RequireProofKeyForCodeExchange()
                    .AllowRefreshTokenFlow()
                    .AllowCustomFlow(PlayerClaims.GuestGrantType);
                server.RegisterScopes(Scopes.OpenId, Scopes.Profile, Scopes.OfflineAccess, PlayerClaims.GameScope);
                server.SetAccessTokenLifetime(TimeSpan.FromMinutes(o.AccessTokenMinutes))
                    .SetRefreshTokenLifetime(TimeSpan.FromDays(o.RefreshTokenDays));
                if (!string.IsNullOrEmpty(o.Issuer)) server.SetIssuer(new Uri(o.Issuer));

                if (!string.IsNullOrEmpty(o.SigningKeyPath) && !string.IsNullOrEmpty(o.EncryptionKeyPath))
                {
                    server.AddSigningKey(LoadRsa(o.SigningKeyPath)).AddEncryptionKey(LoadRsa(o.EncryptionKeyPath));
                }
                else if (env.IsDevelopment() || env.IsEnvironment("Testing"))
                {
                    // временные ключи: после перезапуска выданные токены перестают проверяться — только для разработки
                    server.AddEphemeralSigningKey().AddEphemeralEncryptionKey();
                }
                else
                {
                    throw new InvalidOperationException("Identity:SigningKeyPath и Identity:EncryptionKeyPath обязательны вне разработки");
                }
                server.DisableAccessTokenEncryption();

                var aspNet = server.UseAspNetCore()
                    .EnableAuthorizationEndpointPassthrough()
                    .EnableTokenEndpointPassthrough()
                    .EnableEndSessionEndpointPassthrough();
                if (env.IsDevelopment() || env.IsEnvironment("Testing")) aspNet.DisableTransportSecurityRequirement();
            });
        return services;
    }

    private static RsaSecurityKey LoadRsa(string path)
    {
        var rsa = RSA.Create();
        rsa.ImportFromPem(File.ReadAllText(path));
        return new RsaSecurityKey(rsa);
    }
}
