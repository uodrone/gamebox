using GameBox.Server.Features.Games.Services;
using GameBox.Server.Features.Leaderboards.Dtos;
using GameBox.Server.Features.Leaderboards.Entities;
using GameBox.Server.Features.Leaderboards.Mappers;
using GameBox.Server.Features.Leaderboards.Repositories;
using GameBox.Server.Shared.Errors;
using GameBox.Server.Shared.Options;
using GameBox.Server.Shared.Security;
using Microsoft.Extensions.Options;

namespace GameBox.Server.Features.Leaderboards.Services;

public sealed class LeaderboardService(
    ILeaderboardRepository entries,
    IPlayerRepository players,
    GameCatalog catalog,
    ICurrentPlayer currentPlayer,
    IOptions<GameBoxOptions> options,
    TimeProvider time) : ILeaderboardService
{
    public const string SoloMode = "solo";
    public const int DefaultLimit = 10;
    public const int MaxLimit = 100;

    private string Season => options.Value.Season;

    public async Task<LeaderboardDto> GetAsync(string game, string mode, int? limit, CancellationToken ct)
    {
        var module = catalog.Find(game);
        if (module is null || (mode != SoloMode && module.Info.Modes.All(m => m.Id != mode)))
        {
            throw new NotFoundException(ErrorCodes.UnknownGame, "Такой таблицы нет");
        }
        var me = currentPlayer.Player is { IsGuest: false } account ? account.PlayerId : null;
        var filter = new LeaderboardFilter(game, mode, Season, Math.Clamp(limit ?? DefaultLimit, 1, MaxLimit), me);
        var top = await entries.GetTopAsync(filter, ct);
        var total = await entries.CountAsync(filter, ct);
        var position = me is null ? null : await entries.GetPositionAsync(filter, me, ct);
        return new LeaderboardDto(
            game, mode, Season, total,
            top.Select((row, i) => LeaderboardMapper.ToDto(row, i + 1, me)).ToArray(),
            position is { } p ? LeaderboardMapper.ToDto(p.Row, p.Rank, me) : null);
    }

    public async Task<SoloScoreOutcome> ApplySoloScoreAsync(string game, PlayerIdentity player, long score, DateTimeOffset at, Guid logId, CancellationToken ct)
    {
        await TouchPlayerAsync(player, ct);
        var entry = await entries.GetForUpdateAsync(game, SoloMode, Season, player.PlayerId, ct);
        if (entry is null)
        {
            entries.Add(LeaderboardEntry.FirstSolo(game, Season, player.PlayerId, score, at, logId));
            return new SoloScoreOutcome(Improved: true, Best: score);
        }
        var improved = entry.TryImprove(score, at, logId);
        return new SoloScoreOutcome(improved, entry.Value);
    }

    public async Task ApplyWinAsync(string game, string mode, PlayerIdentity winner, DateTimeOffset at, Guid matchId, CancellationToken ct)
    {
        await TouchPlayerAsync(winner, ct);
        var entry = await entries.GetForUpdateAsync(game, mode, Season, winner.PlayerId, ct);
        if (entry is null) entries.Add(LeaderboardEntry.FirstWin(game, mode, Season, winner.PlayerId, at, matchId));
        else entry.AddWin(at, matchId);
    }

    public async Task<int?> GetRankAsync(string game, string mode, string playerId, CancellationToken ct) =>
        (await entries.GetPositionAsync(new LeaderboardFilter(game, mode, Season, 1, playerId), playerId, ct))?.Rank;

    private async Task TouchPlayerAsync(PlayerIdentity player, CancellationToken ct)
    {
        var existing = await players.GetForUpdateAsync(player.PlayerId, ct);
        if (existing is null) players.Add(new Player(player.PlayerId, player.Nick, time.GetUtcNow()));
        else existing.Rename(player.Nick, time.GetUtcNow());
    }
}
