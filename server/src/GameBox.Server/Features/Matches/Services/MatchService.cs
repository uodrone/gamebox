using GameBox.Server.Features.Matches.Dtos;
using GameBox.Server.Features.Matches.Mappers;
using GameBox.Server.Features.Matches.Repositories;
using GameBox.Server.Shared.Persistence;

namespace GameBox.Server.Features.Matches.Services;

public sealed class MatchService(IMatchRepository matches, IUnitOfWork unitOfWork) : IMatchService
{
    public async Task RecordAsync(MatchRecordDto record, CancellationToken ct)
    {
        if (await matches.ExistsAsync(record.Id, ct)) return;
        matches.Add(MatchMapper.ToEntity(record));
        await unitOfWork.SaveChangesAsync(ct);
    }
}
