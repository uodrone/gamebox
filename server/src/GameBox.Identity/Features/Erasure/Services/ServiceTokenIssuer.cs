using GameBox.Identity.Shared.Options;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using OpenIddict.Server;

namespace GameBox.Identity.Features.Erasure.Services;

/// <summary>
/// Короткоживущий сервисный токен Identity → GameBox: подписан тем же ключом, что и токены игроков (GameBox проверяет по JWKS),
/// с sub=service:identity и player_type=service. Игроком такой токен быть не может (GameBox отклоняет его на игровых эндпоинтах).
/// </summary>
public sealed class ServiceTokenIssuer(IOptionsMonitor<OpenIddictServerOptions> server, IOptions<IdentityServiceOptions> options, TimeProvider time)
{
    public const string Subject = "service:identity";
    public const string ServiceType = "service";
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    /// <summary>Токен или null, если у сервера нет issuer или ключа подписи (тогда доставка откладывается).</summary>
    public string? Issue()
    {
        var o = server.CurrentValue;
        var credentials = o.SigningCredentials.FirstOrDefault();
        if (o.Issuer is null || credentials is null) return null;
        var now = time.GetUtcNow().UtcDateTime;
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = o.Issuer.AbsoluteUri,
            Audience = options.Value.GameAudience,
            IssuedAt = now,
            NotBefore = now,
            Expires = now + Lifetime,
            TokenType = "at+jwt",
            SigningCredentials = credentials,
            Claims = new Dictionary<string, object>
            {
                ["sub"] = Subject,
                ["name"] = "Identity",
                ["player_type"] = ServiceType,
                ["jti"] = Guid.NewGuid().ToString("N"),
            },
        });
    }
}
