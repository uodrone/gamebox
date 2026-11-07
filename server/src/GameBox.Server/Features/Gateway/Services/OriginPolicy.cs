using GameBox.Server.Shared.Options;
using Microsoft.Extensions.Options;

namespace GameBox.Server.Features.Gateway.Services;

/// <summary>Проверка Origin для WebSocket и API (ТЗ 10, 12). В разработке разрешён localhost на любом порту.</summary>
public sealed class OriginPolicy(IOptions<GameBoxOptions> options, IHostEnvironment env)
{
    private readonly HashSet<string> _allowed = new(options.Value.AllowedOrigins.Select(o => o.TrimEnd('/')), StringComparer.OrdinalIgnoreCase);

    public bool IsAllowed(string? origin)
    {
        if (string.IsNullOrEmpty(origin)) return env.IsDevelopment(); // не браузер: только для отладки
        if (_allowed.Contains(origin.TrimEnd('/'))) return true;
        if (!env.IsDevelopment() || !Uri.TryCreate(origin, UriKind.Absolute, out var uri)) return false;
        return uri.Host is "localhost" or "127.0.0.1" or "[::1]" || uri.Host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase);
    }
}
