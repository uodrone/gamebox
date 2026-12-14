using GameBox.Server.Features.Auth.Dtos;
using GameBox.Server.Shared.Options;
using GameBox.Server.Shared.Security;
using Microsoft.Extensions.Options;

namespace GameBox.Server.Features.Auth.Services;

public sealed class AuthService(JwtSigner signer, NickFilter nicks, IOptions<GameBoxOptions> options) : IAuthService
{
    public AuthMethodsResponse GetMethods() => new(Guest: true);

    /// <summary>
    /// Гостевой вход. С прежним токеном браузера — тот же player_id (продление и смена ника),
    /// поэтому вкладки одного браузера — один игрок, а не новый на каждую вкладку.
    /// </summary>
    public LoginResponse LoginAsGuest(GuestLoginRequest request)
    {
        var known = KnownGuest(request.Token);
        var nick = nicks.Clean(request.Nick) ?? known?.Nick ?? nicks.Generate();
        return Issue(new PlayerIdentity(known?.PlayerId ?? $"guest:{Guid.NewGuid():N}", nick, IsGuest: true));
    }

    private PlayerIdentity? KnownGuest(string? token)
    {
        if (string.IsNullOrEmpty(token)) return null;
        var grace = TimeSpan.FromDays(Math.Max(0, options.Value.GuestRenewDays));
        if (!signer.TryValidate(token, options.Value.Audience, out var claims, grace)) return null;
        return PlayerIdentity.FromClaims(claims) is { IsGuest: true } p && p.PlayerId.StartsWith("guest:", StringComparison.Ordinal) ? p : null;
    }

    private LoginResponse Issue(PlayerIdentity player)
    {
        var lifetime = TimeSpan.FromMinutes(options.Value.GuestTokenMinutes);
        var token = signer.Issue(player.ToClaims(), options.Value.Audience, lifetime);
        return new LoginResponse(token, player.PlayerId, player.Nick, signer.Now.Add(lifetime), player.IsGuest);
    }
}
