namespace GameBox.Server.Persistence;

/// <summary>Проверенный сервером соло-забег аккаунта.</summary>
public sealed record SoloRecord(
    string Game,
    string Mode,
    string Season,
    string PlayerId,
    string Nick,
    uint Seed,
    int EndTick,
    int GameVersion,
    int Score,
    IReadOnlyList<int[]> Log,
    DateTimeOffset AchievedAt);

/// <summary>Итог сохранения забега: стал ли он лучшим результатом игрока.</summary>
public sealed record SoloSaveResult(Guid LogId, bool Improved, long Best);

/// <summary>Участник матча.</summary>
public sealed record MatchPlayer(int Seat, string PlayerId, string Nick, bool IsGuest);

/// <summary>Завершённый матч. Ranked = все участники с аккаунтом (матчи с гостями на рейтинг не влияют).</summary>
public sealed record MatchRecord(
    Guid Id,
    string Game,
    string Mode,
    string Season,
    string RoomCode,
    int? WinnerSeat,
    IReadOnlyList<int> Scores,
    int DurationTicks,
    string GameVersion,
    IReadOnlyList<MatchPlayer> Players,
    DateTimeOffset FinishedAt)
{
    public bool Ranked => Players.Count > 0 && Players.All(p => !p.IsGuest);
}

public sealed record LeaderboardQuery(string Game, string Mode, string Season, int Limit, string? PlayerId);

public sealed record LeaderboardRow(int Rank, string PlayerId, string Nick, long Value, DateTimeOffset AchievedAt);

/// <summary>Топ N и позиция текущего игрока (ТЗ FR-4).</summary>
public sealed record LeaderboardPage(string Game, string Mode, string Season, IReadOnlyList<LeaderboardRow> Top, LeaderboardRow? Me, int Total);

/// <summary>Хранилище GameBoxServer. Вызывается вне тика комнаты (ТЗ 4: в тике нет обращений к БД).</summary>
public interface IGameBoxStore
{
    Task<SoloSaveResult> SaveSoloAsync(SoloRecord record, CancellationToken ct);

    Task SaveMatchAsync(MatchRecord record, CancellationToken ct);

    Task<LeaderboardPage> GetLeaderboardAsync(LeaderboardQuery query, CancellationToken ct);
}
