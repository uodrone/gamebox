using System.ComponentModel.DataAnnotations;
using GameBox.Server.Features.Privacy.Services;
using GameBox.Server.Shared.Security;
using GameBox.Server.Shared.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GameBox.Server.Features.Privacy.Controllers;

/// <summary>Служебные операции с данными игроков. Доступны только Identity Server (сервисный токен).</summary>
[ApiController]
[Route($"{ApiRoutes.V1}/players")]
[Authorize(Policy = ServicePolicies.IdentityService)]
[Produces("application/json")]
public sealed class PlayersController(IPlayerErasureService erasure) : ControllerBase
{
    /// <summary>Удалить данные игрока после удаления аккаунта в Identity. Идемпотентно: повтор тоже даёт 204.</summary>
    /// <param name="playerId">sub игрока из токенов Identity.</param>
    /// <param name="ct">Отмена запроса.</param>
    [HttpDelete("{playerId}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Erase([StringLength(128, MinimumLength = 1)] string playerId, CancellationToken ct)
    {
        await erasure.EraseAsync(playerId, ct);
        return NoContent();
    }
}
