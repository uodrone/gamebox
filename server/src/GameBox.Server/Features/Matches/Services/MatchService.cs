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
        var entity = MatchMapper.ToEntity(record);
        // матч мог закончиться уже после удаления аккаунта (токен ещё жил): такой игрок сразу обезличен
        foreach (var participant in entity.Players.Where(p => !p.IsGuest))
        {
            if (await leaderboards.IsErasedAsync(participant.PlayerId, ct)) participant.Anonymize();
        }
        matches.Add(entity);
        // PvP-таблица: число побед; матчи с гостями и ничьи на таблицу не влияют
        if (record.Ranked && record.WinnerSeat is { } seat && record.Players.FirstOrDefault(p => p.Seat == seat) is { } winner)
        {
            await leaderboards.ApplyWinAsync(record.Game, record.Mode, new PlayerIdentity(winner.PlayerId, winner.Nick, IsGuest: false),
                record.FinishedAt, record.Id, ct);
        }
        await unitOfWork.SaveChangesAsync(ct);
    }

    public async Task<int> AnonymizePlayerAsync(string playerId, CancellationToken ct)
    {
        var seats = await matches.GetSeatsOfPlayerForUpdateAsync(playerId, ct);
        foreach (var seat in seats) seat.Anonymize();
        return seats.Count;
    }
}
