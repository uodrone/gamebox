using GameBox.Abstractions;

namespace GameBox.Server.Shared.Replay;

/// <summary>Проверка соло-прогона повтором партии на сервере (FR-4).</summary>
public interface ISoloReplayVerifier
{
    /// <summary>Повторить партию по seed и логу ввода и сравнить с заявленным счётом. Неизвестная игра — NotFoundException.</summary>
    Task<VerifyResult> VerifyAsync(SoloRun run, CancellationToken ct);
}