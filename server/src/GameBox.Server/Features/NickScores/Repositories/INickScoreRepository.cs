using GameBox.Server.Features.NickScores.Entities;

namespace GameBox.Server.Features.NickScores.Repositories;

/// <summary>Рекорды по нику. Порядок таблицы: очки по убыванию, затем кто раньше, затем ключ ника.</summary>
public interface INickScoreRepository
{
    Task<NickScore?> GetForUpdateAsync(string game, string season, string nickKey, CancellationToken ct);

    void Add(NickScore entry);

    /// <summary>Видимые записи с результатом, лучшие первыми.</summary>
    Task<IReadOnlyList<NickScore>> GetTopAsync(string game, string season, int limit, CancellationToken ct);

    Task<int> CountAsync(string game, string season, CancellationToken ct);

    /// <summary>Место записи среди видимых (1 — лучший).</summary>
    Task<int> GetRankAsync(NickScore entry, CancellationToken ct);

    Task<IReadOnlyList<NickScore>> GetHiddenAsync(string game, string season, CancellationToken ct);
}
