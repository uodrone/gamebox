using GameBox.Server.Features.Auth.Dtos;
using GameBox.Server.Features.Auth.Services;
using GameBox.Server.Shared.Web;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace GameBox.Server.Features.Auth.Controllers;

/// <summary>Вход игрока: гостевые и тестовые сессии.</summary>
[ApiController]
[Route(ApiRoutes.V1)]
[Produces("application/json")]
public sealed class AuthController(IAuthService auth) : ControllerBase
{
    /// <summary>Доступные способы входа.</summary>
    [HttpGet("auth-methods")]
    [ProducesResponseType<AuthMethodsResponse>(StatusCodes.Status200OK)]
    public AuthMethodsResponse GetMethods() => auth.GetMethods();

    /// <summary>Гостевой вход: токен выдаётся сразу, без регистрации.</summary>
    [HttpPost("guest-sessions")]
    [EnableRateLimiting(RateLimits.Auth)]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public ActionResult<LoginResponse> CreateGuestSession(GuestLoginRequest request) =>
        StatusCode(StatusCodes.Status201Created, auth.LoginAsGuest(request));

    /// <summary>Тестовый вход аккаунтом по нику (только сервер разработки).</summary>
    [HttpPost("dev-sessions")]
    [EnableRateLimiting(RateLimits.Auth)]
    [ProducesResponseType<LoginResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    public ActionResult<LoginResponse> CreateDevSession(DevLoginRequest request) =>
        StatusCode(StatusCodes.Status201Created, auth.LoginAsDevAccount(request));
}
