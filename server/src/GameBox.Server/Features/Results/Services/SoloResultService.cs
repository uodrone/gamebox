using GameBox.Abstractions;
using GameBox.Server.Features.Games.Services;
using GameBox.Server.Features.Leaderboards.Services;
using GameBox.Server.Features.Results.Dtos;
using GameBox.Server.Features.Results.Mappers;
using GameBox.Server.Features.Results.Repositories;
using GameBox.Server.Shared.Errors;
using GameBox.Server.Shared.Observability;
using GameBox.Server.Shared.Persistence;
using GameBox.Server.Shared.Security;

namespace GameBox.Server.Features.Results.Services;

/// <summary>
/// Сервер повторяет партию по seed и логу; в таблицу попадают только аккаунты, гостю возвращается подтверждённый счёт.
/// Повтор — CPU-задача, поэтому их число одновременно ограничено.
/// </summary>
public sealed class SoloResultService(
    GameCatalog catalog,
    IInputLogRepository logs,
    ILeaderboardService leaderboards,
    IUnitOfWork unitOfWork,
    ICurrentPlayer currentPlayer,
    TimeProvider time,
    GameBoxMetrics metrics,
    ILogger<SoloResultService> logger) : ISoloResultService
{
    private static readonly SemaphoreSlim Replays = new(Math.Max(1, Environment.ProcessorCount - 1));

    public async Task<SoloResultDto> SubmitAsync(SoloResultRequest request, CancellationToken ct)
    {
        var player = currentPlayer.Required;
        var module = catalog.Find(request.Game) ?? throw new NotFoundException(ErrorCodes.UnknownGame, "Такой игры нет");

        VerifyResult verdict;
        await Replays.WaitAsync(ct);
        try
        {
            var verify = new VerifyRequest("solo", request.Seed, request.EndTick, request.Log, request.Score, request.Version);
            verdict = await Task.Run(() => module.Verify(verify), ct);
        }
        finally
        {
            Replays.Release();
        }
        metrics.SoloVerified(request.Game, verdict.Accepted);
        logger.LogInformation(
            "Соло {Game}: игрок {Player}, заявлено {Claimed}, насчитано {Score}, принято {Accepted} ({Reason})",
            request.Game, player.PlayerId, request.Score, verdict.Score, verdict.Accepted, verdict.Reason);

        if (!verdict.Accepted) return new SoloResultDto(false, false, false, verdict.Score, verdict.Round, null, null, verdict.Reason);
        if (player.IsGuest) return new SoloResultDto(true, false, false, verdict.Score, verdict.Round, null, null, "guest_not_stored");
        if (await leaderboards.IsErasedAsync(player.PlayerId, ct)) return new SoloResultDto(true, false, false, verdict.Score, verdict.Round, null, null, "account_deleted");

        var now = time.GetUtcNow();
        var log = InputLogMapper.ToEntity(request, player.PlayerId, Guid.CreateVersion7(), now);
        logs.Add(log);
        var outcome = await leaderboards.ApplySoloScoreAsync(request.Game, player, verdict.Score, now, log.Id, ct);
        await unitOfWork.SaveChangesAsync(ct);
        var rank = await leaderboards.GetRankAsync(request.Game, LeaderboardService.SoloMode, player.PlayerId, ct);
        return new SoloResultDto(true, true, outcome.Improved, verdict.Score, verdict.Round, outcome.Best, rank, null);
    }

    public async Task<int> ErasePlayerLogsAsync(string playerId, CancellationToken ct)
    {
        var all = await logs.GetOfPlayerForUpdateAsync(playerId, ct);
        foreach (var log in all) logs.Remove(log);
        return all.Count;
    }
}
