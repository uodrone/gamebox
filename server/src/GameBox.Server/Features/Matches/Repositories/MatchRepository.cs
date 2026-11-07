using GameBox.Server.Features.Matches.Entities;
using GameBox.Server.Shared.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GameBox.Server.Features.Matches.Repositories;

public sealed class MatchRepository(GameBoxDbContext db) : IMatchRepository
{
    public Task<bool> ExistsAsync(Guid id, CancellationToken ct) => db.Matches.AsNoTracking().AnyAsync(m => m.Id == id, ct);

    public void Add(Match match) => db.Matches.Add(match);

    public async Task<IReadOnlyList<MatchPlayer>> GetSeatsOfPlayerForUpdateAsync(string playerId, CancellationToken ct) =>
        await db.MatchPlayers.Where(p => p.PlayerId == playerId).ToListAsync(ct);
}
