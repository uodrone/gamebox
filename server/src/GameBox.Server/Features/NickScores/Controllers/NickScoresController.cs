using GameBox.Server.Features.NickScores.Dtos;
using GameBox.Server.Features.NickScores.Services;
using GameBox.Server.Shared.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace GameBox.Server.Features.NickScores.Controllers;

/// <summary>Рекорды по нику (отдельная версия игры без аккаунтов): сохранить результат, таблица, скрытие ников.</summary>
[ApiController]
[Route($"{ApiRoutes.V1}/nick-scores")]
[Produces("application/json")]
public sealed class NickScoresController(INickScoreService scores) : ControllerBase
{
    /// <summary>
    /// Сохранить соло-результат под ником: сервер повторяет партию и записывает лучший результат ника.
    /// Нужен гостевой токен: ник закрепляется за гостем (браузером), который первым записал под ним результат;
    /// под чужим ником результат не сохраняется (reason = nick_taken).
    /// </summary>
    [HttpPost]
    [Authorize]
    [EnableRateLimiting(RateLimits.Results)]
    [RequestSizeLimit(4 * 1024 * 1024)]
    [ProducesResponseType<NickScoreResultDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public Task<NickScoreResultDto> Submit(NickScoreRequest request, CancellationToken ct) => scores.SubmitAsync(request, ct);

    /// <summary>Таблица рекордов игры.</summary>
    /// <param name="game">Игра, например snowcraft.</param>
    /// <param name="limit">Сколько строк (1–100, по умолчанию 10).</param>
    /// <param name="ct">Отмена запроса.</param>
    [HttpGet("{game}")]
    [ProducesResponseType<NickBoardDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<NickBoardDto> GetBoard(string game, [FromQuery] int? limit, CancellationToken ct) => scores.GetBoardAsync(game, limit, ct);

    /// <summary>Скрытые ники (администратор, заголовок X-Admin-Token).</summary>
    [HttpGet("{game}/hidden")]
    [ServiceFilter<NickAdminFilter>]
    [EnableRateLimiting(RateLimits.Auth)]
    [ProducesResponseType<IReadOnlyList<HiddenNickDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public Task<IReadOnlyList<HiddenNickDto>> GetHidden(string game, CancellationToken ct) => scores.GetHiddenAsync(game, ct);

    /// <summary>Скрыть ник из таблицы и запретить ему новые результаты (администратор).</summary>
    [HttpPut("{game}/hidden/{nick}")]
    [ServiceFilter<NickAdminFilter>]
    [EnableRateLimiting(RateLimits.Auth)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Hide(string game, string nick, CancellationToken ct)
    {
        await scores.HideAsync(game, nick, ct);
        return NoContent();
    }

    /// <summary>Вернуть скрытый ник в таблицу (администратор).</summary>
    [HttpDelete("{game}/hidden/{nick}")]
    [ServiceFilter<NickAdminFilter>]
    [EnableRateLimiting(RateLimits.Auth)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Restore(string game, string nick, CancellationToken ct)
    {
        await scores.RestoreAsync(game, nick, ct);
        return NoContent();
    }
}
