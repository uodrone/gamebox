using GameBox.Identity.Features.Tokens.Services;
using GameBox.Identity.Shared.Options;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace GameBox.Identity.Features.Clients.Services;

/// <summary>
/// Регистрация клиента платформы и области gamebox при старте (из конфигурации, идемпотентно).
/// Клиент публичный: секрета нет, защита кода — PKCE.
/// </summary>
public sealed class ClientRegistrar(
    IOpenIddictApplicationManager applications,
    IOpenIddictScopeManager scopes,
    IOptions<IdentityServiceOptions> options,
    ILogger<ClientRegistrar> logger)
{
    public async Task EnsureAsync(CancellationToken ct)
    {
        var o = options.Value;
        var client = new OpenIddictApplicationDescriptor
        {
            ClientId = o.WebClientId,
            ClientType = ClientTypes.Public,
            ConsentType = ConsentTypes.Implicit, // первая сторона: отдельного экрана согласия на доступ нет
            DisplayName = "GameBox",
            Permissions =
            {
                Permissions.Endpoints.Authorization,
                Permissions.Endpoints.Token,
                Permissions.Endpoints.EndSession,
                Permissions.Endpoints.Revocation,
                Permissions.GrantTypes.AuthorizationCode,
                Permissions.GrantTypes.RefreshToken,
                Permissions.Prefixes.GrantType + PlayerClaims.GuestGrantType,
                Permissions.ResponseTypes.Code,
                Permissions.Scopes.Profile,
                Permissions.Prefixes.Scope + Scopes.OfflineAccess,
                Permissions.Prefixes.Scope + PlayerClaims.GameScope,
            },
            Requirements = { Requirements.Features.ProofKeyForCodeExchange },
        };
        foreach (var uri in o.RedirectUris) client.RedirectUris.Add(new Uri(uri));
        foreach (var uri in o.PostLogoutRedirectUris) client.PostLogoutRedirectUris.Add(new Uri(uri));

        if (await applications.FindByClientIdAsync(o.WebClientId, ct) is { } existing) await applications.UpdateAsync(existing, client, ct);
        else await applications.CreateAsync(client, ct);

        var scope = new OpenIddictScopeDescriptor { Name = PlayerClaims.GameScope, DisplayName = "Игры GameBox", Resources = { o.GameAudience } };
        if (await scopes.FindByNameAsync(PlayerClaims.GameScope, ct) is { } existingScope) await scopes.UpdateAsync(existingScope, scope, ct);
        else await scopes.CreateAsync(scope, ct);

        logger.LogInformation("Клиент {ClientId} зарегистрирован, redirect URI: {Uris}", o.WebClientId, string.Join(", ", o.RedirectUris));
    }
}
