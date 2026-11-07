namespace GameBox.Identity.Features.Erasure.Services;

/// <summary>Постановка задания на стирание данных игрока в GameBox. Сохраняется вместе с изменениями сценария (одна транзакция).</summary>
public interface IErasureQueue
{
    void Enqueue(string playerId);
}
