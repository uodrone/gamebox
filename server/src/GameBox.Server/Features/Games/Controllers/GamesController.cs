using GameBox.Server.Features.Games.Dtos;
using GameBox.Server.Features.Games.Mappers;
using GameBox.Server.Features.Games.Services;
using GameBox.Server.Shared.Web;
using Microsoft.AspNetCore.Mvc;

namespace GameBox.Server.Features.Games.Controllers;

/// <summary>Каталог игр платформы.</summary>
[ApiController]
[Route($"{ApiRoutes.V1}/games")]
[Produces("application/json")]
public sealed class GamesController(GameCatalog catalog) : ControllerBase
{
    /// <summary>Подключённые игры и их сетевые режимы.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<GameDto>>(StatusCodes.Status200OK)]
    public IReadOnlyList<GameDto> GetList() => catalog.All.Select(m => GameMapper.ToDto(m.Info)).ToArray();
}
