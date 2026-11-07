using GameBox.Identity.Features.Erasure.Entities;
using GameBox.Identity.Shared.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GameBox.Identity.Features.Erasure.Repositories;

public sealed class PendingErasureRepository(IdentityDb db) : IPendingErasureRepository
{
    public void Add(PendingErasure erasure) => db.Set<PendingErasure>().Add(erasure);

    public async Task<IReadOnlyList<PendingErasure>> GetDueForUpdateAsync(DateTimeOffset now, int limit, CancellationToken ct) =>
        await db.Set<PendingErasure>()
            .Where(e => e.DeliveredAt == null && e.NextAttemptAt <= now)
            .OrderBy(e => e.NextAttemptAt)
            .Take(limit)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<PendingErasure>> GetOfPlayerAsync(string playerId, CancellationToken ct) =>
        await db.Set<PendingErasure>().AsNoTracking().Where(e => e.PlayerId == playerId).ToListAsync(ct);
}
