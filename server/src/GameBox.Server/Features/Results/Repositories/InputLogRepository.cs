using Microsoft.EntityFrameworkCore;
using GameBox.Server.Features.Results.Entities;
using GameBox.Server.Shared.Persistence;

namespace GameBox.Server.Features.Results.Repositories;

public sealed class InputLogRepository(GameBoxDbContext db) : IInputLogRepository
{
    public void Add(InputLog log) => db.InputLogs.Add(log);

    public async Task<IReadOnlyList<InputLog>> GetOfPlayerForUpdateAsync(string playerId, CancellationToken ct) =>
        await db.InputLogs.Where(l => l.PlayerId == playerId).ToListAsync(ct);

    public void Remove(InputLog log) => db.InputLogs.Remove(log);
}
