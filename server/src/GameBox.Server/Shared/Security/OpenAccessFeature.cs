using System.Security.Cryptography;
using System.Text;
using GameBox.Server.Shared.Options;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace GameBox.Server.Shared.Security;

/// <summary>
/// Режим без авторизации: аутентификация выключена, каждый запрос работает с анонимным игроком.
/// Игрок определяется по IP (реальному, с учётом заголовков прокси), поэтому комнаты, очередь
/// поиска и гостевые сценарии работают как раньше, но без токенов.
/// JWT (HS256) по-прежнему используется для билетов комнат.
/// </summary>
public static class OpenAccessFeature
{
    public static IServiceCollection AddOpenAccessFeature(this IServiceCollection services)
    {
        // Билеты комнат (TicketService) по-прежнему подписываются HS256.
        services.AddSingleton<JwtSigner>();
        // Проверка ников (NickScoreService и другие).
        services.AddSingleton(sp => new NickFilter(sp.GetRequiredService<IOptions<GameBoxOptions>>().Value.BlockedNickWords));
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentPlayer, OpenAccessPlayer>();
        return services;
    }

    /// <summary>Анонимный игрок: стабильный псевдоним по IP запроса.</summary>
    public sealed class OpenAccessPlayer(IHttpContextAccessor http) : ICurrentPlayer
    {
        public PlayerIdentity Player
        {
            get
            {
                var ctx = http.HttpContext
                    ?? throw new InvalidOperationException("ICurrentPlayer может использоваться только внутри HTTP-запроса");
                var ip = ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                var digest = SHA256.HashData(System.Text.Encoding.UTF8.GetBytes("gamebox-open:" + ip));
                var id = "anon-" + Convert.ToHexString(digest[..8]).ToLowerInvariant();
                return new PlayerIdentity(id, "Гость", true);
            }
        }

        public PlayerIdentity Required => Player;
    }
}