using GameBox.Server.Features.Leaderboards.Entities;

namespace GameBox.Server.Features.Leaderboards.Repositories;

public interface IPlayerRepository
{
    /// <summary>Отслеживаемый игрок для изменения или null.</summary>
    Task<Player?> GetForUpdateAsync(string playerId, CancellationToken ct);

    void Add(Player player);

    void Remove(Player player);

    /// <summary>Аккаунт удалён (есть отметка об удалении).</summary>
    Task<bool> IsErasedAsync(string playerId, CancellationToken ct);

    void AddErased(ErasedPlayer erased);
}
