using System.Security.Cryptography;
using System.Text;
using GameBox.Server.Features.Auth.Dtos;
using GameBox.Server.Shared.Errors;
using GameBox.Server.Shared.Options;
using GameBox.Server.Shared.Security;
using Microsoft.Extensions.Options;

namespace GameBox.Server.Features.Auth.Services;

public sealed class AuthService(JwtSigner signer, NickFilter nicks, IOptions<GameBoxOptions> options, IHostEnvironment env) : IAuthService
{
    private bool DevAccountsEnabled => options.Value.DevAccounts && env.IsDevelopment();

    public AuthMethodsResponse GetMethods() => new(
        Guest: true,
        DevAccount: DevAccountsEnabled,
        Identity: string.IsNullOrEmpty(options.Value.IdentityAuthority) ? null : options.Value.IdentityAuthority,
        ClientId: string.IsNullOrEmpty(options.Value.IdentityAuthority) ? null : options.Value.IdentityClientId);

    public LoginResponse LoginAsGuest(GuestLoginRequest request)
    {
        var nick = nicks.Clean(request.Nick) ?? nicks.Generate();
        return Issue(new PlayerIdentity($"guest:{Guid.NewGuid():N}", nick, IsGuest: true));
    }

    /// <summary>Тестовый аккаунт: один и тот же ник даёт один и тот же player_id. Заменяется входом через Identity на этапе 3.</summary>
    public LoginResponse LoginAsDevAccount(DevLoginRequest request)
    {
        if (!DevAccountsEnabled) throw new NotFoundException("not_found", "Тестовый вход отключён");
        var nick = nicks.Clean(request.Nick) ?? throw new BusinessRuleException("bad_nick", "Недопустимый ник");
        var id = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(nick.ToLowerInvariant())))[..24];
        return Issue(new PlayerIdentity($"dev:{id}", nick, IsGuest: false));
    }

    private LoginResponse Issue(PlayerIdentity player)
    {
        var lifetime = TimeSpan.FromMinutes(options.Value.GuestTokenMinutes);
        var token = signer.Issue(player.ToClaims(), options.Value.Audience, lifetime);
        return new LoginResponse(token, player.PlayerId, player.Nick, signer.Now.Add(lifetime), player.IsGuest);
    }
}
