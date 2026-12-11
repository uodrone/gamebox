using GameBox.Server.Features.Matches.Dtos;
using GameBox.Server.Features.Matches.Mappers;
using GameBox.Server.Features.Matches.Repositories;
using GameBox.Server.Shared.Persistence;
using GameBox.Server.Shared.Security;

namespace GameBox.Server.Features.Matches.Services;

public sealed class MatchService(IMatchRepository matches, IUnitOfWork unitOfWork) : IMatchService
{
    public async Task RecordAsync(MatchRecordDto record, CancellationToken ct)
    {
        if (await matches.ExistsAsync(record.Id, ct)) return;
        var entity = MatchMapper.ToEntity(record);
        matches.Add(entity);
        await unitOfWork.SaveChangesAsync(ct);
    }

    public async Task<int> AnonymizePlayerAsync(string playerId, CancellationToken ct)
    {
        var seats = await matches.GetSeatsOfPlayerForUpdateAsync(playerId, ct);
        foreach (var seat in seats) seat.Anonymize();
        return seats.Count;
    }
}
