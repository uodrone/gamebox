using GameBox.Abstractions;
using GameBox.Server.Auth;
using GameBox.Server.Games;
using GameBox.Server.Persistence;
using Microsoft.Extensions.Options;

namespace GameBox.Server.Leaderboards;

/// <summary>Итог отправки соло-результата: проверка повтором и (для аккаунтов) запись в таблицу.</summary>
public sealed record SoloSubmitResult(bool Accepted, bool Stored, bool Improved, int Score, int Round, long? Best, int? Rank, string? Reason);

/// <summary>
/// Соло-результаты (FR-4): сервер повторяет партию по seed и логу; в таблицу попадают только аккаунты,
/// гостю возвращается подтверждённый счёт и предложение войти. Повтор — CPU-задача, поэтому их число одновременно ограничено.
/// </summary>
public sealed class SoloResultService(GameCatalog catalog, IGameBoxStore store, IOptions<GameBoxOptions> options, TimeProvider time, ILogger<SoloResultService> logger)
{
    private static readonly SemaphoreSlim Replays = new(Math.Max(1, Environment.ProcessorCount - 1));

    public async Task<SoloSubmitResult?> SubmitAsync(PlayerIdentity player, string game, VerifyRequest request, CancellationToken ct)
    {
        if (catalog.Find(game) is not { } module) return null;

        VerifyResult verdict;
        await Replays.WaitAsync(ct);
        try
        {
            verdict = await Task.Run(() => module.Verify(request), ct);
        }
        finally
        {
            Replays.Release();
        }
        logger.LogInformation(
            "Соло {Game}: игрок {Player}, заявлено {Claimed}, насчитано {Score}, принято {Accepted} ({Reason})",
            game, player.PlayerId, request.ClaimedScore, verdict.Score, verdict.Accepted, verdict.Reason);

        if (!verdict.Accepted) return new SoloSubmitResult(false, false, false, verdict.Score, verdict.Round, null, null, verdict.Reason);
        if (player.IsGuest) return new SoloSubmitResult(true, false, false, verdict.Score, verdict.Round, null, null, "guest_not_stored");

        var season = options.Value.Season;
        var saved = await store.SaveSoloAsync(
            new SoloRecord(game, "solo", season, player.PlayerId, player.Nick, request.Seed, request.EndTick, request.Version,
                verdict.Score, request.Log, time.GetUtcNow()),
            ct);
        var page = await store.GetLeaderboardAsync(new LeaderboardQuery(game, "solo", season, 1, player.PlayerId), ct);
        return new SoloSubmitResult(true, true, saved.Improved, verdict.Score, verdict.Round, saved.Best, page.Me?.Rank, null);
    }
}
