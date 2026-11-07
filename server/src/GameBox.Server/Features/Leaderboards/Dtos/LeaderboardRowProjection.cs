namespace GameBox.Server.Features.Leaderboards.Dtos;

/// <summary>Строка таблицы, собранная проекцией прямо в SQL (внутренняя: содержит player_id).</summary>
public sealed record LeaderboardRowProjection(string PlayerId, string Nick, long Value, DateTimeOffset AchievedAt);
