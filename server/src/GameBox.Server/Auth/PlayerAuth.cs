using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;

namespace GameBox.Server.Auth;

/// <summary>Игрок из токена: sub, тип (гость или аккаунт), ник.</summary>
public sealed record PlayerIdentity(string PlayerId, string Nick, bool IsGuest)
{
    public static PlayerIdentity? FromClaims(JsonObject claims)
    {
        var sub = claims["sub"]?.GetValue<string>();
        var nick = claims["name"]?.GetValue<string>();
        var type = claims["typ"]?.GetValue<string>();
        if (string.IsNullOrEmpty(sub) || string.IsNullOrEmpty(nick)) return null;
        return new PlayerIdentity(sub, nick, type != "account");
    }
}

/// <summary>Выпуск гостевых токенов и чтение игрока из заголовка Authorization.</summary>
public sealed class PlayerAuth(JwtSigner signer, IOptions<GameBoxOptions> options, NickFilter nicks)
{
    public (string Token, PlayerIdentity Player, DateTimeOffset Expires) IssueGuest(string? requestedNick)
    {
        var nick = nicks.Clean(requestedNick) ?? nicks.Generate();
        var player = new PlayerIdentity($"guest:{Guid.NewGuid():N}", nick, IsGuest: true);
        var lifetime = TimeSpan.FromMinutes(options.Value.GuestTokenMinutes);
        var token = signer.Issue(
            new JsonObject { ["sub"] = player.PlayerId, ["name"] = nick, ["typ"] = "guest" },
            options.Value.Audience,
            lifetime);
        return (token, player, signer.Now.Add(lifetime));
    }

    /// <summary>
    /// Тестовый аккаунт для разработки: один и тот же ник даёт один и тот же player_id.
    /// Заменяется входом через Identity Server на этапе 3.
    /// </summary>
    public (string Token, PlayerIdentity Player, DateTimeOffset Expires)? IssueDevAccount(string? requestedNick)
    {
        if (nicks.Clean(requestedNick) is not { } nick) return null;
        var id = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(nick.ToLowerInvariant())))[..24];
        var player = new PlayerIdentity($"dev:{id}", nick, IsGuest: false);
        var lifetime = TimeSpan.FromMinutes(options.Value.GuestTokenMinutes);
        var token = signer.Issue(
            new JsonObject { ["sub"] = player.PlayerId, ["name"] = nick, ["typ"] = "account" },
            options.Value.Audience,
            lifetime);
        return (token, player, signer.Now.Add(lifetime));
    }

    public PlayerIdentity? FromRequest(HttpRequest request)
    {
        var header = request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.Ordinal)) return null;
        return signer.TryValidate(header["Bearer ".Length..].Trim(), options.Value.Audience, out var claims)
            ? PlayerIdentity.FromClaims(claims)
            : null;
    }
}
