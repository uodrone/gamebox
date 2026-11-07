using GameBox.Server.Features.Leaderboards.Services;
using GameBox.Server.Features.Matches.Services;
using GameBox.Server.Features.Privacy.Dtos;
using GameBox.Server.Features.Results.Services;
using GameBox.Server.Shared.Persistence;

namespace GameBox.Server.Features.Privacy.Services;

/// <summary>
/// Сценарий удаления: записи таблиц лидеров, кеш ника и логи соло-прогонов удаляются, в истории матчей игрок
/// обезличивается (соперник сохраняет свой результат), ставится отметка об удалении. Всё — одним сохранением.
/// </summary>
public sealed class PlayerErasureService(
    ILeaderboardService leaderboards,
    ISoloResultService results,
    IMatchService matches,
    IUnitOfWork unitOfWork,
    TimeProvider time,
    ILogger<PlayerErasureService> logger) : IPlayerErasureService
{
    public async Task<PlayerErasureResult> EraseAsync(string playerId, CancellationToken ct)
    {
        var entries = await leaderboards.ErasePlayerAsync(playerId, time.GetUtcNow(), ct);
        var logs = await results.ErasePlayerLogsAsync(playerId, ct);
        var seats = await matches.AnonymizePlayerAsync(playerId, ct);
        await unitOfWork.SaveChangesAsync(ct);
        var result = new PlayerErasureResult(entries, logs, seats);
        logger.LogInformation("Данные игрока {PlayerId} удалены: записей таблиц {Entries}, логов {Logs}, мест в матчах {Seats}",
            playerId, entries, logs, seats);
        return result;
    }
}
