using GameBox.Identity.Features.Erasure.Entities;
using GameBox.Identity.Features.Erasure.Repositories;

namespace GameBox.Identity.Features.Erasure.Services;

public sealed class ErasureQueue(IPendingErasureRepository erasures, TimeProvider time) : IErasureQueue
{
    public void Enqueue(string playerId) => erasures.Add(new PendingErasure(playerId, time.GetUtcNow()));
}
