using GameBox.Abstractions;
using GameBox.Server.Features.Games.Services;
using GameBox.Server.Features.Results.Dtos;
using GameBox.Server.Shared.Errors;
using GameBox.Server.Shared.Observability;

namespace GameBox.Server.Features.Results.Services;

/// <summary>Повтор — CPU-задача, поэтому одновременных повторов не больше, чем ядер минус одно.</summary>
public sealed class SoloReplayVerifier(GameCatalog catalog, GameBoxMetrics metrics) : ISoloReplayVerifier
{
    private static readonly SemaphoreSlim Replays = new(Math.Max(1, Environment.ProcessorCount - 1));

    public async Task<VerifyResult> VerifyAsync(SoloResultRequest request, CancellationToken ct)
    {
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
        return verdict;
    }
}
