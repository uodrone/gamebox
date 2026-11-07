using GameBox.Server.Features.Results.Dtos;
using GameBox.Server.Features.Results.Services;
using GameBox.Server.Shared.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace GameBox.Server.Features.Results.Controllers;

/// <summary>Соло-результаты: серверная проверка и запись в таблицу.</summary>
[ApiController]
[Authorize]
[Route($"{ApiRoutes.V1}/solo-results")]
[Produces("application/json")]
public sealed class SoloResultsController(ISoloResultService results) : ControllerBase
{
    /// <summary>Отправить прогон (seed + лог ввода); сервер повторит партию и сравнит итог.</summary>
    [HttpPost]
    [EnableRateLimiting(RateLimits.Results)]
    [RequestSizeLimit(4 * 1024 * 1024)]
    [ProducesResponseType<SoloResultDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<SoloResultDto> Submit(SoloResultRequest request, CancellationToken ct) => results.SubmitAsync(request, ct);
}
