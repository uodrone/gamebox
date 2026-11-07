using GameBox.Server.Features.Matchmaking.Dtos;
using GameBox.Server.Features.Matchmaking.Services;
using GameBox.Server.Shared.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameBox.Server.Features.Matchmaking.Controllers;

/// <summary>Быстрая игра со случайным соперником.</summary>
[ApiController]
[Authorize]
[Route($"{ApiRoutes.V1}/quick-matches")]
[Produces("application/json")]
public sealed class QuickMatchesController(IQuickMatchService quickMatches) : ControllerBase
{
    /// <summary>Встать в очередь; ответ приходит, когда соперник найден или истекло время ожидания (по умолчанию 15 с).</summary>
    [HttpPost]
    [ProducesResponseType<QuickMatchDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<QuickMatchDto> Find(QuickMatchRequest request, CancellationToken ct) => quickMatches.FindAsync(request, ct);

    /// <summary>Выйти из очереди.</summary>
    [HttpDelete("current")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public IActionResult Cancel()
    {
        quickMatches.Cancel();
        return NoContent();
    }
}
