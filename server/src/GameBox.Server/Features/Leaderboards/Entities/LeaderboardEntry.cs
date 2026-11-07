namespace GameBox.Server.Features.Leaderboards.Entities;

/// <summary>
/// Запись таблицы лидеров: одна на игрока в игре, режиме и сезоне.
/// Ранжирование: Value по убыванию, при равенстве выше тот, кто достиг значения раньше (AchievedAt).
/// </summary>
public sealed class LeaderboardEntry
{
    private LeaderboardEntry()
    {
    }

    public LeaderboardEntry(string game, string mode, string season, string playerId, long value, DateTimeOffset achievedAt)
    {
        Game = game;
        Mode = mode;
        Season = season;
        PlayerId = playerId;
        Value = value;
        AchievedAt = achievedAt;
    }

    public string Game { get; private set; } = "";

    public string Mode { get; private set; } = "";

    public string Season { get; private set; } = "";

    public string PlayerId { get; private set; } = "";

    public long Value { get; private set; }

    public DateTimeOffset AchievedAt { get; private set; }

    /// <summary>Лог ввода, которым подтверждён соло-результат.</summary>
    public Guid? LogId { get; private set; }

    /// <summary>Последний матч, принёсший победу.</summary>
    public Guid? MatchId { get; private set; }

    /// <summary>Соло: новый результат засчитывается только если он строго лучше (при равенстве остаётся более ранний).</summary>
    public bool TryImprove(long value, DateTimeOffset achievedAt, Guid logId)
    {
        if (value <= Value) return false;
        Value = value;
        AchievedAt = achievedAt;
        LogId = logId;
        MatchId = null;
        return true;
    }

    /// <summary>Дуэль: ещё одна победа.</summary>
    public void AddWin(DateTimeOffset achievedAt, Guid matchId)
    {
        Value++;
        AchievedAt = achievedAt;
        MatchId = matchId;
    }

    public static LeaderboardEntry FirstSolo(string game, string season, string playerId, long value, DateTimeOffset at, Guid logId) =>
        new(game, "solo", season, playerId, value, at) { LogId = logId };

    public static LeaderboardEntry FirstWin(string game, string mode, string season, string playerId, DateTimeOffset at, Guid matchId) =>
        new(game, mode, season, playerId, 1, at) { MatchId = matchId };
}
