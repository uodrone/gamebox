using GameBox.Server.Features.Matches.Entities;

namespace GameBox.Server.Features.Matches.Repositories;

public interface IMatchRepository
{
    Task<bool> ExistsAsync(Guid id, CancellationToken ct);

    void Add(Match match);

    /// <summary>Отслеживаемые места игрока во всех матчах (для обезличивания при удалении аккаунта).</summary>
    Task<IReadOnlyList<MatchPlayer>> GetSeatsOfPlayerForUpdateAsync(string playerId, CancellationToken ct);
}
