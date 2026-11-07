using GameBox.Server.Features.Results.Entities;
using GameBox.Server.Shared.Persistence;

namespace GameBox.Server.Features.Results.Repositories;

public sealed class InputLogRepository(GameBoxDbContext db) : IInputLogRepository
{
    public void Add(InputLog log) => db.InputLogs.Add(log);
}
