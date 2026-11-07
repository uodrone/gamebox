using GameBox.Server.Features.Results.Entities;

namespace GameBox.Server.Features.Results.Repositories;

public interface IInputLogRepository
{
    void Add(InputLog log);
}
