using GameBox.Server.Features.Results.Dtos;

namespace GameBox.Server.Features.Results.Services;

/// <summary>Соло-результаты (FR-4): проверка повтором и запись в таблицу для аккаунтов.</summary>
public interface ISoloResultService
{
    Task<SoloResultDto> SubmitAsync(SoloResultRequest request, CancellationToken ct);
}
