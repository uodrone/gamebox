using GameBox.Server.Features.Leaderboards.Entities;
using GameBox.Server.Shared.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GameBox.Server.Features.Leaderboards.Repositories;

public sealed class PlayerRepository(GameBoxDbContext db) : IPlayerRepository
{
    public async Task<Player?> GetForUpdateAsync(string playerId, CancellationToken ct) =>
        db.Players.Local.FirstOrDefault(p => p.PlayerId == playerId)
        ?? await db.Players.FirstOrDefaultAsync(p => p.PlayerId == playerId, ct);

    public void Add(Player player) => db.Players.Add(player);
}
