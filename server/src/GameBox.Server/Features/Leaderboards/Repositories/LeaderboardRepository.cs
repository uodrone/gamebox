using GameBox.Server.Features.Leaderboards.Dtos;
using GameBox.Server.Features.Leaderboards.Entities;
using GameBox.Server.Features.Leaderboards.Mappers;
using GameBox.Server.Shared.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GameBox.Server.Features.Leaderboards.Repositories;

/// <summary>
/// Таблицы лидеров на EF Core. Порядок: value по убыванию, затем achieved_at по возрастанию, затем player_id
/// (чтобы при полном равенстве порядок был стабильным). Наружу — только готовые строки, не IQueryable.
/// </summary>
public sealed class LeaderboardRepository(GameBoxDbContext db) : ILeaderboardRepository
{
    public async Task<LeaderboardEntry?> GetForUpdateAsync(string game, string mode, string season, string playerId, CancellationToken ct) =>
        db.LeaderboardEntries.Local.FirstOrDefault(e => e.Game == game && e.Mode == mode && e.Season == season && e.PlayerId == playerId)
        ?? await db.LeaderboardEntries.FirstOrDefaultAsync(
            e => e.Game == game && e.Mode == mode && e.Season == season && e.PlayerId == playerId, ct);

    public void Add(LeaderboardEntry entry) => db.LeaderboardEntries.Add(entry);

    public async Task<IReadOnlyList<LeaderboardEntry>> GetAllOfPlayerForUpdateAsync(string playerId, CancellationToken ct) =>
        await db.LeaderboardEntries.Where(e => e.PlayerId == playerId).ToListAsync(ct);

    public void Remove(LeaderboardEntry entry) => db.LeaderboardEntries.Remove(entry);

    public async Task<IReadOnlyList<LeaderboardRowProjection>> GetTopAsync(LeaderboardFilter filter, CancellationToken ct)
    {
        var top = await Scope(filter)
            .OrderByDescending(e => e.Value).ThenBy(e => e.AchievedAt).ThenBy(e => e.PlayerId)
            .Take(filter.Limit)
            .Select(LeaderboardMapper.EntryProjection)
            .ToListAsync(ct);
        var nicks = await NicksAsync(top.Select(r => r.PlayerId).ToList(), ct);
        return top.Select(r => LeaderboardMapper.WithNick(r, nicks)).ToList();
    }

    public Task<int> CountAsync(LeaderboardFilter filter, CancellationToken ct) => Scope(filter).CountAsync(ct);

    public async Task<(LeaderboardRowProjection Row, int Rank)?> GetPositionAsync(LeaderboardFilter filter, string playerId, CancellationToken ct)
    {
        var row = await Scope(filter).Where(e => e.PlayerId == playerId).Select(LeaderboardMapper.EntryProjection).FirstOrDefaultAsync(ct);
        if (row is null) return null;
        var better = await Scope(filter).CountAsync(
            o => o.Value > row.Value
                 || (o.Value == row.Value && (o.AchievedAt < row.AchievedAt
                     || (o.AchievedAt == row.AchievedAt && string.Compare(o.PlayerId, row.PlayerId) < 0))),
            ct);
        var nicks = await NicksAsync([playerId], ct);
        return (LeaderboardMapper.WithNick(row, nicks), better + 1);
    }

    private IQueryable<LeaderboardEntry> Scope(LeaderboardFilter filter) =>
        db.LeaderboardEntries.AsNoTracking().Where(e => e.Game == filter.Game && e.Mode == filter.Mode && e.Season == filter.Season);

    private Task<Dictionary<string, string>> NicksAsync(List<string> playerIds, CancellationToken ct) =>
        db.Players.AsNoTracking().Where(p => playerIds.Contains(p.PlayerId)).ToDictionaryAsync(p => p.PlayerId, p => p.Nick, ct);
}
