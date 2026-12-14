using GameBox.Server.Features.Games.Services;
using GameBox.Server.Features.NickScores.Dtos;
using GameBox.Server.Features.NickScores.Entities;
using GameBox.Server.Features.NickScores.Mappers;
using GameBox.Server.Features.NickScores.Repositories;
using GameBox.Server.Shared.Replay;
using GameBox.Server.Shared.Errors;
using GameBox.Server.Shared.Options;
using GameBox.Server.Shared.Persistence;
using GameBox.Server.Shared.Security;
using Microsoft.Extensions.Options;

namespace GameBox.Server.Features.NickScores.Services;

public sealed class NickScoreService(
    ISoloReplayVerifier verifier,
    INickScoreRepository scores,
    GameCatalog catalog,
    NickFilter nicks,
    IUnitOfWork unitOfWork,
    ICurrentPlayer currentPlayer,
    IOptions<GameBoxOptions> options,
    TimeProvider time,
    ILogger<NickScoreService> logger) : INickScoreService
{
    public const int DefaultLimit = 10;
    public const int MaxLimit = 100;
    public const string BadNick = "bad_nick";
    public const string NickBlocked = "nick_blocked";
    /// <summary>Ник закреплён за другим браузером.</summary>
    public const string NickTaken = "nick_taken";

    private string Season => options.Value.Season;

    public async Task<NickScoreResultDto> SubmitAsync(NickScoreRequest request, CancellationToken ct)
    {
        EnsureEnabled();
        var nick = nicks.Clean(request.Nick) ?? throw new BusinessRuleException(BadNick, "Такой ник нельзя использовать, выберите другой");
        var run = request.Run;
        var verdict = await verifier.VerifyAsync(run, ct);
        logger.LogInformation(
            "Рекорд по нику {Game}: ник {Nick}, заявлено {Claimed}, насчитано {Score}, принято {Accepted} ({Reason})",
            run.Game, nick, run.Score, verdict.Score, verdict.Accepted, verdict.Reason);
        if (!verdict.Accepted) return new NickScoreResultDto(false, false, false, nick, verdict.Score, verdict.Round, null, null, verdict.Reason);

        var key = NickFilter.Key(nick);
        var now = time.GetUtcNow();
        var owner = currentPlayer.Required.PlayerId;
        var entry = await scores.GetForUpdateAsync(run.Game, Season, key, ct);
        if (entry is { Hidden: true }) return new NickScoreResultDto(true, false, false, nick, verdict.Score, verdict.Round, null, null, NickBlocked);
        if (entry is not null && !entry.IsAvailableTo(owner))
        {
            return new NickScoreResultDto(true, false, false, nick, verdict.Score, verdict.Round, null, null, NickTaken);
        }

        bool improved;
        if (entry is null)
        {
            entry = new NickScore(Guid.CreateVersion7(), run.Game, Season, key, nick, owner, verdict.Score, verdict.Round, now);
            scores.Add(entry);
            improved = verdict.Score > 0;
        }
        else
        {
            entry.ClaimBy(owner);
            improved = entry.TryImprove(nick, verdict.Score, verdict.Round, now);
        }
        await unitOfWork.SaveChangesAsync(ct);
        int? rank = entry.Value > 0 ? await scores.GetRankAsync(entry, ct) : null;
        return new NickScoreResultDto(true, true, improved, nick, verdict.Score, verdict.Round, entry.Value, rank, null);
    }

    public async Task<NickBoardDto> GetBoardAsync(string game, int? limit, CancellationToken ct)
    {
        EnsureEnabled();
        EnsureGame(game);
        var take = Math.Clamp(limit ?? DefaultLimit, 1, MaxLimit);
        var top = await scores.GetTopAsync(game, Season, take, ct);
        var total = await scores.CountAsync(game, Season, ct);
        return new NickBoardDto(game, Season, top.Select((e, i) => NickScoreMapper.ToRow(e, i + 1)).ToList(), total);
    }

    public async Task<IReadOnlyList<HiddenNickDto>> GetHiddenAsync(string game, CancellationToken ct)
    {
        EnsureEnabled();
        EnsureGame(game);
        return (await scores.GetHiddenAsync(game, Season, ct)).Select(NickScoreMapper.ToHidden).ToList();
    }

    public async Task HideAsync(string game, string nick, CancellationToken ct)
    {
        EnsureEnabled();
        EnsureGame(game);
        var key = NickFilter.Key(nick);
        if (key.Length == 0) throw new BusinessRuleException(BadNick, "Пустой ник");
        var now = time.GetUtcNow();
        var entry = await scores.GetForUpdateAsync(game, Season, key, ct);
        if (entry is null) scores.Add(NickScore.Blocked(Guid.CreateVersion7(), game, Season, key, nick.Trim(), now));
        else entry.Hide(now);
        await unitOfWork.SaveChangesAsync(ct);
        logger.LogWarning("Ник {Nick} скрыт администратором в таблице {Game}", nick, game);
    }

    public async Task RestoreAsync(string game, string nick, CancellationToken ct)
    {
        EnsureEnabled();
        EnsureGame(game);
        var entry = await scores.GetForUpdateAsync(game, Season, NickFilter.Key(nick), ct)
                    ?? throw new NotFoundException("nick_not_found", "Такого ника в таблице нет");
        entry.Restore();
        await unitOfWork.SaveChangesAsync(ct);
        logger.LogWarning("Ник {Nick} возвращён администратором в таблицу {Game}", nick, game);
    }

    private void EnsureEnabled()
    {
        if (!options.Value.NickScores.Enabled) throw new NotFoundException("not_found", "Рекорды по нику выключены");
    }

    private void EnsureGame(string game)
    {
        if (catalog.Find(game) is null) throw new NotFoundException(ErrorCodes.UnknownGame, "Такой игры нет");
    }
}
