using System.Security.Claims;
using GameBox.Identity.Features.Accounts.Entities;
using GameBox.Identity.Shared.Options;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace GameBox.Identity.Features.Tokens.Services;

/// <summary>Набор claims для токенов игрока: аккаунт или гость, ник, аудитория сервера игр, области и назначения.</summary>
public sealed class PlayerPrincipalFactory(IOptions<IdentityServiceOptions> options)
{
    private const string AuthenticationType = "GameBox.Identity";

    public ClaimsPrincipal ForAccount(ApplicationUser user, IEnumerable<string> scopes) =>
        Create(user.Id, user.Nick, PlayerClaims.Account, scopes);

    public ClaimsPrincipal ForGuest(string playerId, string nick, IEnumerable<string> scopes) =>
        Create(playerId, nick, PlayerClaims.Guest, scopes);

    private ClaimsPrincipal Create(string subject, string nick, string playerType, IEnumerable<string> scopes)
    {
        var identity = new ClaimsIdentity(
            authenticationType: AuthenticationType,
            nameType: Claims.Name,
            roleType: Claims.Role);
        identity.SetClaim(Claims.Subject, subject)
            .SetClaim(Claims.Name, nick)
            .SetClaim(PlayerClaims.PlayerType, playerType);
        identity.SetScopes(scopes);
        identity.SetResources(options.Value.GameAudience);
        identity.SetDestinations(static claim => claim.Type switch
        {
            Claims.Subject or Claims.Name or PlayerClaims.PlayerType => [Destinations.AccessToken, Destinations.IdentityToken],
            _ => [Destinations.AccessToken],
        });
        return new ClaimsPrincipal(identity);
    }
}
