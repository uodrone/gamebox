using System.Security.Claims;
using System.Text.Json.Nodes;

namespace GameBox.Server.Shared.Security;

/// <summary>Игрок из токена: sub, тип (гость или аккаунт), ник.</summary>
public sealed record PlayerIdentity(string PlayerId, string Nick, bool IsGuest)
{
    public const string SubjectClaim = "sub";
    public const string NickClaim = "name";
    public const string TypeClaim = "typ";

    /// <summary>Тип игрока в токенах Identity Server.</summary>
    public const string PlayerTypeClaim = "player_type";
    public const string AccountType = "account";
    public const string GuestType = "guest";

    public static PlayerIdentity? FromClaims(JsonObject claims)
    {
        var sub = claims[SubjectClaim]?.GetValue<string>();
        var nick = claims[NickClaim]?.GetValue<string>();
        var type = claims[TypeClaim]?.GetValue<string>();
        if (string.IsNullOrEmpty(sub) || string.IsNullOrEmpty(nick)) return null;
        return new PlayerIdentity(sub, nick, type != AccountType);
    }

    public static PlayerIdentity? FromPrincipal(ClaimsPrincipal principal)
    {
        var sub = principal.FindFirstValue(SubjectClaim);
        var nick = principal.FindFirstValue(NickClaim);
        if (string.IsNullOrEmpty(sub) || string.IsNullOrEmpty(nick)) return null;
        var type = principal.FindFirstValue(PlayerTypeClaim) ?? principal.FindFirstValue(TypeClaim);
        if (type == ServicePolicies.ServiceType) return null; // сервисный токен не игрок
        return new PlayerIdentity(sub, nick, type != AccountType);
    }

    public ClaimsPrincipal ToPrincipal(string scheme) => new(new ClaimsIdentity(
        [new Claim(SubjectClaim, PlayerId), new Claim(NickClaim, Nick), new Claim(TypeClaim, IsGuest ? GuestType : AccountType)],
        scheme, NickClaim, null));

    public JsonObject ToClaims() => new()
    {
        [SubjectClaim] = PlayerId,
        [NickClaim] = Nick,
        [TypeClaim] = IsGuest ? GuestType : AccountType,
    };
}
