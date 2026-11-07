using GameBox.Server.Features.Matchmaking.Dtos;

namespace GameBox.Server.Features.Matchmaking.Services;

/// <summary>Быстрые случайные сессии (FR-3) для текущего игрока.</summary>
public interface IQuickMatchService
{
    /// <summary>Ждать соперника не дольше настроенного времени.</summary>
    Task<QuickMatchDto> FindAsync(QuickMatchRequest request, CancellationToken ct);

    /// <summary>Выйти из очереди.</summary>
    bool Cancel();
}
