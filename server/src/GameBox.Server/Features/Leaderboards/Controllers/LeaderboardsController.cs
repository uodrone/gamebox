using GameBox.Server.Features.Leaderboards.Dtos;
using GameBox.Server.Features.Leaderboards.Services;
using GameBox.Server.Shared.Web;
using Microsoft.AspNetCore.Mvc;

namespace GameBox.Server.Features.Leaderboards.Controllers;

/// <summary>Таблицы лидеров по играм и режимам.</summary>
[ApiController]
[Route($"{ApiRoutes.V1}/leaderboards")]
[Produces("application/json")]
public sealed class LeaderboardsController(ILeaderboardService leaderboards) : ControllerBase
{
    /// <summary>Топ N и позиция текущего игрока (если передан токен аккаунта).</summary>
    /// <param name="game">Игра, например snowcraft.</param>
    /// <param name="mode">solo — очки против компьютера, duel — победы в дуэлях.</param>
    /// <param name="limit">Сколько строк топа (1–100, по умолчанию 10).</param>
    /// <param name="ct">Отмена запроса.</param>
    [HttpGet("{game}/{mode}")]
    [ProducesResponseType<LeaderboardDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<LeaderboardDto> Get(string game, string mode, [FromQuery] int? limit, CancellationToken ct) =>
        leaderboards.GetAsync(game, mode, limit, ct);
}
