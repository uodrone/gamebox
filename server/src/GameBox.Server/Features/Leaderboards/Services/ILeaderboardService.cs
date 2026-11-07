using GameBox.Server.Features.Leaderboards.Dtos;
using GameBox.Server.Shared.Security;

namespace GameBox.Server.Features.Leaderboards.Services;

/// <summary>
/// Таблицы лидеров. Другие домены (результаты соло, матчи) меняют таблицы только через этот сервис;
/// сохранение — их Unit of Work в конце сценария.
/// </summary>
public interface ILeaderboardService
{
    /// <summary>Таблица для игры и режима: топ N и позиция текущего игрока.</summary>
    Task<LeaderboardDto> GetAsync(string game, string mode, int? limit, CancellationToken ct);

    /// <summary>Учесть подтверждённый соло-результат аккаунта (без сохранения).</summary>
    Task<SoloScoreOutcome> ApplySoloScoreAsync(string game, PlayerIdentity player, long score, DateTimeOffset at, Guid logId, CancellationToken ct);

    /// <summary>Засчитать победу в матче аккаунтов (без сохранения).</summary>
    Task ApplyWinAsync(string game, string mode, PlayerIdentity winner, DateTimeOffset at, Guid matchId, CancellationToken ct);

    /// <summary>Аккаунт удалён: его результаты больше не принимаются.</summary>
    Task<bool> IsErasedAsync(string playerId, CancellationToken ct);

    /// <summary>Удалить записи игрока во всех таблицах и кеш ника, поставить отметку об удалении (без сохранения). Возвращает число удалённых записей.</summary>
    Task<int> ErasePlayerAsync(string playerId, DateTimeOffset at, CancellationToken ct);

    /// <summary>Место игрока в таблице или null.</summary>
    Task<int?> GetRankAsync(string game, string mode, string playerId, CancellationToken ct);
}
