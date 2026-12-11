using GameBox.Server.Features.Rooms.Dtos;
using GameBox.Server.Features.Rooms.Services;
using GameBox.Server.Shared.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace GameBox.Server.Features.Rooms.Controllers;

/// <summary>Комнаты для игры с другом по ссылке.</summary>
[ApiController]
[Route($"{ApiRoutes.V1}/rooms")]
[Produces("application/json")]
public sealed class RoomsController(IRoomService roomService) : ControllerBase
{
    /// <summary>Создать комнату и занять первое место; код комнаты идёт в ссылку-приглашение.</summary>
    [HttpPost]
    [ProducesResponseType<RoomTicketDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public ActionResult<RoomTicketDto> Create([FromBody] CreateRoomRequest request)
    {
        var ticket = roomService.Create(request);
        return CreatedAtAction(nameof(Get), new { code = ticket.Code }, ticket);
    }

    /// <summary>Сведения о комнате: статус и число занятых мест.</summary>
    [HttpGet("{code}")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimits.Join)]
    [ProducesResponseType<RoomDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public RoomDto Get(string code) => roomService.Get(code);

    /// <summary>Занять место в комнате по коду из приглашения.</summary>
    [HttpPost("{code}/seats")]
    [EnableRateLimiting(RateLimits.Join)]
    [ProducesResponseType<RoomTicketDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public ActionResult<RoomTicketDto> TakeSeat(string code, [FromBody] TakeSeatRequest? request) =>
        StatusCode(StatusCodes.Status201Created, roomService.TakeSeat(code, request?.Nick));
}

/// <summary>Занять место в комнате. Ник — в режиме без авторизации (по нему сервер узнаёт игрока).</summary>
/// <param name="Nick">Ник игрока, 2–24 символа.</param>
public sealed record TakeSeatRequest(string? Nick);
