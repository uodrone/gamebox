using GameBox.Server.Features.Leaderboards.Services;
using GameBox.Server.Features.Matches.Dtos;
using GameBox.Server.Features.Matches.Mappers;
using GameBox.Server.Features.Matches.Repositories;
using GameBox.Server.Shared.Persistence;
using GameBox.Server.Shared.Security;

namespace GameBox.Server.Features.Matches.Services;

public sealed class MatchService(IMatchRepository matches, ILeaderboardService leaderboards, IUnitOfWork unitOfWork) : IMatchService
{
    public async Task RecordAsync(MatchRecordDto record, CancellationToken ct)
    {
        if (await matches.ExistsAsync(record.Id, ct)) return;
        matches.Add(MatchMapper.ToEntity(record));
        // PvP-таблица: число побед; матчи с гостями и ничьи на таблицу не влияют
        if (record.Ranked && record.WinnerSeat is { } seat && record.Players.FirstOrDefault(p => p.Seat == seat) is { } winner)
        {
            await leaderboards.ApplyWinAsync(record.Game, record.Mode, new PlayerIdentity(winner.PlayerId, winner.Nick, IsGuest: false),
                record.FinishedAt, record.Id, ct);
        }
        await unitOfWork.SaveChangesAsync(ct);
    }
}
