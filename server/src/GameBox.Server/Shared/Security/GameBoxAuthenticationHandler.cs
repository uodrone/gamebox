using System.Text.Encodings.Web;
using GameBox.Server.Shared.Errors;
using GameBox.Server.Shared.Options;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace GameBox.Server.Shared.Security;

/// <summary>
/// Аутентификация по Bearer-токену игрока (JWT HS256, этап 2). На этапе 3 схема заменяется на JwtBearer с JWKS от Identity,
/// контроллеры не меняются: они видят только <c>[Authorize]</c> и <see cref="ICurrentPlayer"/>.
/// </summary>
public sealed class GameBoxAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> schemeOptions,
    ILoggerFactory loggers,
    UrlEncoder encoder,
    JwtSigner signer,
    IOptions<GameBoxOptions> options,
    IProblemDetailsService problems)
    : AuthenticationHandler<AuthenticationSchemeOptions>(schemeOptions, loggers, encoder)
{
    public const string SchemeName = "GameBoxBearer";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers.Authorization.ToString();
        if (!header.StartsWith("Bearer ", StringComparison.Ordinal)) return Task.FromResult(AuthenticateResult.NoResult());
        if (!signer.TryValidate(header["Bearer ".Length..].Trim(), options.Value.Audience, out var claims)
            || PlayerIdentity.FromClaims(claims) is not { } player)
        {
            return Task.FromResult(AuthenticateResult.Fail("Недействительный токен"));
        }
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(player.ToPrincipal(SchemeName), SchemeName)));
    }

    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status401Unauthorized,
            Detail = "Нужен токен игрока (гостевой вход: POST /api/v1/guest-sessions)",
            Instance = Request.Path,
        };
        problem.Extensions["code"] = ErrorCodes.Unauthorized;
        await problems.WriteAsync(new ProblemDetailsContext { HttpContext = Context, ProblemDetails = problem });
    }
}
