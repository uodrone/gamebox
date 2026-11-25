using GameBox.Server.Features.NickScores.Entities;
using GameBox.Server.Shared.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GameBox.Server.Features.NickScores.Repositories;

public sealed class NickScoreRepository(GameBoxDbContext db) : INickScoreRepository
{
    public async Task<NickScore?> GetForUpdateAsync(string game, string season, string nickKey, CancellationToken ct) =>
        db.NickScores.Local.FirstOrDefault(e => e.Game == game && e.Season == season && e.NickKey == nickKey)
        ?? await db.NickScores.FirstOrDefaultAsync(e => e.Game == game && e.Season == season && e.NickKey == nickKey, ct);

    public void Add(NickScore entry) => db.NickScores.Add(entry);

    public async Task<IReadOnlyList<NickScore>> GetTopAsync(string game, string season, int limit, CancellationToken ct) =>
        await Visible(game, season)
            .OrderByDescending(e => e.Value).ThenBy(e => e.AchievedAt).ThenBy(e => e.NickKey)
            .Take(limit)
            .ToListAsync(ct);

    public Task<int> CountAsync(string game, string season, CancellationToken ct) => Visible(game, season).CountAsync(ct);

    public async Task<int> GetRankAsync(NickScore entry, CancellationToken ct)
    {
        var better = await Visible(entry.Game, entry.Season).CountAsync(
            o => o.Value > entry.Value
                 || (o.Value == entry.Value && (o.AchievedAt < entry.AchievedAt
                     || (o.AchievedAt == entry.AchievedAt && string.Compare(o.NickKey, entry.NickKey) < 0))),
            ct);
        return better + 1;
    }

    public async Task<IReadOnlyList<NickScore>> GetHiddenAsync(string game, string season, CancellationToken ct) =>
        await db.NickScores.AsNoTracking()
            .Where(e => e.Game == game && e.Season == season && e.Hidden)
            .OrderByDescending(e => e.HiddenAt)
            .ToListAsync(ct);

    private IQueryable<NickScore> Visible(string game, string season) =>
        db.NickScores.AsNoTracking().Where(e => e.Game == game && e.Season == season && !e.Hidden && e.Value > 0);
}
