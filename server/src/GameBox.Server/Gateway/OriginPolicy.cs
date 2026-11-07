using Microsoft.Extensions.Options;

namespace GameBox.Server.Gateway;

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

/// <summary>Ограничение числа одновременных соединений с одного IP.</summary>
public sealed class ConnectionLimiter(IOptions<GameBoxOptions> options)
{
    private readonly Dictionary<string, int> _counts = new(StringComparer.Ordinal);
    private readonly Lock _lock = new();

    public bool TryAcquire(string ip)
    {
        lock (_lock)
        {
            var n = _counts.GetValueOrDefault(ip);
            if (n >= options.Value.MaxConnectionsPerIp) return false;
            _counts[ip] = n + 1;
            return true;
        }
    }

    public void Release(string ip)
    {
        lock (_lock)
        {
            if (!_counts.TryGetValue(ip, out var n)) return;
            if (n <= 1) _counts.Remove(ip);
            else _counts[ip] = n - 1;
        }
    }
}
