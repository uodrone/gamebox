using GameBox.Identity.Features.Erasure.Entities;

namespace GameBox.Identity.Features.Erasure.Repositories;

public interface IPendingErasureRepository
{
    void Add(PendingErasure erasure);

    /// <summary>Отслеживаемые недоставленные задания, срок попытки которых наступил, — самые ранние первыми.</summary>
    Task<IReadOnlyList<PendingErasure>> GetDueForUpdateAsync(DateTimeOffset now, int limit, CancellationToken ct);

    /// <summary>Задания игрока (для проверок и диагностики).</summary>
    Task<IReadOnlyList<PendingErasure>> GetOfPlayerAsync(string playerId, CancellationToken ct);
}
