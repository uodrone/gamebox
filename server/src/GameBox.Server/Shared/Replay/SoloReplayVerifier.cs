using GameBox.Abstractions;
using GameBox.Server.Features.Games.Services;
using GameBox.Server.Shared.Errors;
using GameBox.Server.Shared.Observability;

namespace GameBox.Server.Shared.Replay;

/// <summary>Повтор — CPU-задача, поэтому одновременных повторов не больше, чем ядер минус одно.</summary>
public sealed class SoloReplayVerifier(GameCatalog catalog, GameBoxMetrics metrics) : ISoloReplayVerifier
{
    private static readonly SemaphoreSlim Replays = new(Math.Max(1, Environment.ProcessorCount - 1));

    public async Task<VerifyResult> VerifyAsync(SoloRun run, CancellationToken ct)
    {
        var module = catalog.Find(run.Game) ?? throw new NotFoundException(ErrorCodes.UnknownGame, "Такой игры нет");
        VerifyResult verdict;
        await Replays.WaitAsync(ct);
        try
        {
            var verify = new VerifyRequest("solo", run.Seed, run.EndTick, run.Log, run.Score, run.Version);
            verdict = await Task.Run(() => module.Verify(verify), ct);
        }
        finally
        {
            Replays.Release();
        }
        metrics.SoloVerified(run.Game, verdict.Accepted);
        return verdict;
    }
}