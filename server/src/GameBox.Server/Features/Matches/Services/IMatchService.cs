using GameBox.Server.Features.Matches.Dtos;

namespace GameBox.Server.Features.Matches.Services;

public interface IMatchService
{
    /// <summary>Записать матч и (для матчей аккаунтов) победу в таблицу. Повторная запись того же матча ничего не меняет.</summary>
    Task RecordAsync(MatchRecordDto record, CancellationToken ct);
}
