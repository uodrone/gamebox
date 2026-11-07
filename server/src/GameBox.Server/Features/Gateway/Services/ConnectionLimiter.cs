using GameBox.Server.Shared.Options;
using Microsoft.Extensions.Options;

namespace GameBox.Server.Features.Gateway.Services;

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
