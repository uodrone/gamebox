using GameBox.Server.Features.Leaderboards.Entities;

namespace GameBox.Server.Features.Leaderboards.Repositories;

public interface IPlayerRepository
{
    /// <summary>Отслеживаемый игрок для изменения или null.</summary>
    Task<Player?> GetForUpdateAsync(string playerId, CancellationToken ct);

    void Add(Player player);
}
