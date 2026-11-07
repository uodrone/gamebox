using GameBox.Server.Features.Results.Entities;

namespace GameBox.Server.Features.Results.Repositories;

public interface IInputLogRepository
{
    void Add(InputLog log);

    Task<IReadOnlyList<InputLog>> GetOfPlayerForUpdateAsync(string playerId, CancellationToken ct);

    void Remove(InputLog log);
}
