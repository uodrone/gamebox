using GameBox.Server.Features.Leaderboards.Dtos;
using GameBox.Server.Features.Leaderboards.Entities;

namespace GameBox.Server.Features.Leaderboards.Repositories;

/// <summary>Репозиторий агрегата «запись таблицы лидеров».</summary>
public interface ILeaderboardRepository
{
    /// <summary>Отслеживаемая запись игрока для изменения или null.</summary>
    Task<LeaderboardEntry?> GetForUpdateAsync(string game, string mode, string season, string playerId, CancellationToken ct);

    void Add(LeaderboardEntry entry);

    /// <summary>Все отслеживаемые записи игрока во всех таблицах и сезонах (для удаления аккаунта).</summary>
    Task<IReadOnlyList<LeaderboardEntry>> GetAllOfPlayerForUpdateAsync(string playerId, CancellationToken ct);

    void Remove(LeaderboardEntry entry);

    /// <summary>Первые filter.Limit строк в порядке таблицы.</summary>
    Task<IReadOnlyList<LeaderboardRowProjection>> GetTopAsync(LeaderboardFilter filter, CancellationToken ct);

    /// <summary>Сколько игроков в таблице.</summary>
    Task<int> CountAsync(LeaderboardFilter filter, CancellationToken ct);

    /// <summary>Строка игрока и его место или null, если его нет в таблице.</summary>
    Task<(LeaderboardRowProjection Row, int Rank)?> GetPositionAsync(LeaderboardFilter filter, string playerId, CancellationToken ct);
}
