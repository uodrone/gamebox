namespace GameBox.Server.Persistence;

/// <summary>
/// Хранилище в памяти процесса: для разработки без PostgreSQL и для тестов.
/// Повторяет правила PostgresStore (лучший результат, победы, ранжирование), но теряется при перезапуске.
/// </summary>
public sealed class InMemoryStore : IGameBoxStore
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, string> _nicks = [];
    private readonly Dictionary<(string Game, string Mode, string Season, string Player), (long Value, DateTimeOffset At)> _entries = [];
    private readonly Dictionary<Guid, byte[]> _logs = [];
    private readonly HashSet<Guid> _matches = [];

    public int MatchCount
    {
        get { lock (_lock) return _matches.Count; }
    }

    public Task<SoloSaveResult> SaveSoloAsync(SoloRecord r, CancellationToken ct)
    {
        var logId = Guid.CreateVersion7();
        var packed = InputLogCodec.Encode(r.Log);
        lock (_lock)
        {
            _nicks[r.PlayerId] = r.Nick;
            _logs[logId] = packed;
            var key = (r.Game, r.Mode, r.Season, r.PlayerId);
            var improved = !_entries.TryGetValue(key, out var old) || r.Score > old.Value;
            if (improved) _entries[key] = (r.Score, r.AchievedAt);
            return Task.FromResult(new SoloSaveResult(logId, improved, _entries[key].Value));
        }
    }

    public Task SaveMatchAsync(MatchRecord r, CancellationToken ct)
    {
        lock (_lock)
        {
            if (!_matches.Add(r.Id)) return Task.CompletedTask;
            if (r.Ranked && r.WinnerSeat is { } seat && r.Players.FirstOrDefault(p => p.Seat == seat) is { } winner)
            {
                foreach (var p in r.Players) _nicks[p.PlayerId] = p.Nick;
                var key = (r.Game, r.Mode, r.Season, winner.PlayerId);
                var value = _entries.TryGetValue(key, out var old) ? old.Value + 1 : 1;
                _entries[key] = (value, r.FinishedAt);
            }
        }
        return Task.CompletedTask;
    }

    public Task<LeaderboardPage> GetLeaderboardAsync(LeaderboardQuery q, CancellationToken ct)
    {
        lock (_lock)
        {
            var ranked = _entries
                .Where(e => e.Key.Game == q.Game && e.Key.Mode == q.Mode && e.Key.Season == q.Season)
                .OrderByDescending(e => e.Value.Value)
                .ThenBy(e => e.Value.At)
                .ThenBy(e => e.Key.Player, StringComparer.Ordinal)
                .Select((e, i) => new LeaderboardRow(i + 1, e.Key.Player, _nicks.GetValueOrDefault(e.Key.Player, "?"), e.Value.Value, e.Value.At))
                .ToList();
            var me = q.PlayerId is null ? null : ranked.FirstOrDefault(r => r.PlayerId == q.PlayerId);
            return Task.FromResult(new LeaderboardPage(q.Game, q.Mode, q.Season, ranked.Take(q.Limit).ToList(), me, ranked.Count));
        }
    }
}
