using GameBox.Server.Features.Matches.Entities;

namespace GameBox.Server.Features.Matches.Repositories;

public interface IMatchRepository
{
    Task<bool> ExistsAsync(Guid id, CancellationToken ct);

    void Add(Match match);
}
