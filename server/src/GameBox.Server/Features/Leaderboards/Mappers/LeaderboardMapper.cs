using System.Linq.Expressions;
using GameBox.Server.Features.Leaderboards.Dtos;
using GameBox.Server.Features.Leaderboards.Entities;

namespace GameBox.Server.Features.Leaderboards.Mappers;

public static class LeaderboardMapper
{
    /// <summary>Проекция записи в строку таблицы — выполняется в SQL (ник подставляется отдельным запросом).</summary>
    public static readonly Expression<Func<LeaderboardEntry, LeaderboardRowProjection>> EntryProjection =
        e => new LeaderboardRowProjection(e.PlayerId, "", e.Value, e.AchievedAt);

    public static LeaderboardRowProjection WithNick(LeaderboardRowProjection row, IReadOnlyDictionary<string, string> nicks) =>
        row with { Nick = nicks.GetValueOrDefault(row.PlayerId, "?") };

    public static LeaderboardRowDto ToDto(LeaderboardRowProjection row, int rank, string? myPlayerId) =>
        new(rank, row.Nick, row.Value, row.AchievedAt, row.PlayerId == myPlayerId);
}
