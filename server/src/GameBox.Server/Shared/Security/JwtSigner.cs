using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using GameBox.Server.Shared.Options;
using Microsoft.Extensions.Options;

namespace GameBox.Server.Shared.Security;

/// <summary>
/// Минимальный JWT HS256: выпуск и проверка подписи, срока и аудитории.
/// Этап 2 ТЗ («выдача токенов в формате JWT заглушкой»). На этапе 3 токены игрока будет выпускать Identity Server
/// (RS256 + JWKS), а здесь останутся только короткоживущие билеты в комнату.
/// </summary>
public sealed class JwtSigner
{
    private readonly byte[] _key;
    private readonly TimeProvider _time;

    public JwtSigner(IOptions<GameBoxOptions> options, TimeProvider time)
    {
        var secret = options.Value.TokenSecret;
        if (string.IsNullOrWhiteSpace(secret) || secret.Length < 32)
        {
            throw new InvalidOperationException(
                "GameBox:TokenSecret должен быть задан и иметь длину не меньше 32 символов (.env → GameBox__TokenSecret).");
        }
        _key = Encoding.UTF8.GetBytes(secret);
        _time = time;
    }

    public DateTimeOffset Now => _time.GetUtcNow();

    public string Issue(JsonObject claims, string audience, TimeSpan lifetime)
    {
        var now = _time.GetUtcNow();
        claims["aud"] = audience;
        claims["iat"] = now.ToUnixTimeSeconds();
        claims["exp"] = now.Add(lifetime).ToUnixTimeSeconds();
        var header = Base64Url("{\"alg\":\"HS256\",\"typ\":\"JWT\"}"u8);
        var payload = Base64Url(Encoding.UTF8.GetBytes(claims.ToJsonString()));
        var signature = Base64Url(HMACSHA256.HashData(_key, Encoding.ASCII.GetBytes($"{header}.{payload}")));
        return $"{header}.{payload}.{signature}";
    }

    /// <summary>Проверить токен; при успехе вернуть claims.</summary>
    /// <param name="token">Токен JWT.</param>
    /// <param name="audience">Ожидаемая аудитория.</param>
    /// <param name="claims">Claims при успехе.</param>
    /// <param name="expiredGrace">Сколько токен остаётся годным после срока: только для продления гостя, не для входа.</param>
    public bool TryValidate(string? token, string audience, out JsonObject claims, TimeSpan expiredGrace = default)
    {
        claims = [];
        if (string.IsNullOrEmpty(token) || token.Length > 2048) return false;
        var parts = token.Split('.');
        if (parts.Length != 3) return false;
        try
        {
            var expected = HMACSHA256.HashData(_key, Encoding.ASCII.GetBytes($"{parts[0]}.{parts[1]}"));
            if (!CryptographicOperations.FixedTimeEquals(expected, FromBase64Url(parts[2]))) return false;
            if (JsonNode.Parse(FromBase64Url(parts[0])) is not JsonObject header) return false;
            if (header["alg"]?.GetValue<string>() != "HS256") return false;
            if (JsonNode.Parse(FromBase64Url(parts[1])) is not JsonObject payload) return false;
            if (payload["aud"]?.GetValue<string>() != audience) return false;
            var exp = payload["exp"]?.GetValue<long>() ?? 0;
            if (exp + (long)expiredGrace.TotalSeconds <= _time.GetUtcNow().ToUnixTimeSeconds()) return false;
            claims = payload;
            return true;
        }
        catch (Exception e) when (e is JsonException or FormatException or InvalidOperationException)
        {
            return false;
        }
    }

    private static string Base64Url(ReadOnlySpan<byte> data) =>
        Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] FromBase64Url(string s)
    {
        var b = s.Replace('-', '+').Replace('_', '/');
        b = b.PadRight(b.Length + (4 - b.Length % 4) % 4, '=');
        return Convert.FromBase64String(b);
    }
}
