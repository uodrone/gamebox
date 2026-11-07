using GameBox.Server.Features.Privacy.Dtos;

namespace GameBox.Server.Features.Privacy.Services;

/// <summary>Удаление данных игрока по запросу Identity, когда пользователь удалил аккаунт (ТЗ 5).</summary>
public interface IPlayerErasureService
{
    /// <summary>Стереть данные игрока в одной транзакции. Повторный вызов безопасен (ничего не найдёт).</summary>
    Task<PlayerErasureResult> EraseAsync(string playerId, CancellationToken ct);
}
