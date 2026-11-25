using GameBox.Server.Features.NickScores.Dtos;

namespace GameBox.Server.Features.NickScores.Services;

/// <summary>Рекорды по нику: проверка партии повтором, лучший результат ника, скрытие ников администратором.</summary>
public interface INickScoreService
{
    Task<NickScoreResultDto> SubmitAsync(NickScoreRequest request, CancellationToken ct);

    Task<NickBoardDto> GetBoardAsync(string game, int? limit, CancellationToken ct);

    Task<IReadOnlyList<HiddenNickDto>> GetHiddenAsync(string game, CancellationToken ct);

    /// <summary>Скрыть ник из таблицы и запретить ему новые результаты (если ника ещё нет — запретить заранее).</summary>
    Task HideAsync(string game, string nick, CancellationToken ct);

    /// <summary>Вернуть скрытый ник в таблицу.</summary>
    Task RestoreAsync(string game, string nick, CancellationToken ct);
}
