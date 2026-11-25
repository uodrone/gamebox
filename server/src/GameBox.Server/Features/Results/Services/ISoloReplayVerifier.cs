using GameBox.Abstractions;
using GameBox.Server.Features.Results.Dtos;

namespace GameBox.Server.Features.Results.Services;

/// <summary>Проверка соло-прогона повтором партии на сервере (FR-4). Общая для таблиц аккаунтов и рекордов по нику.</summary>
public interface ISoloReplayVerifier
{
    /// <summary>Повторить партию по seed и логу ввода и сравнить с заявленным счётом. Неизвестная игра — NotFoundException.</summary>
    Task<VerifyResult> VerifyAsync(SoloResultRequest request, CancellationToken ct);
}
