using System.Security.Claims;
using GameBox.Identity.Features.Accounts.Entities;
using GameBox.Identity.Features.Accounts.Services;
using GameBox.Identity.Features.Tokens.Services;
using Microsoft.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using OpenIddict.Abstractions;
using OpenIddict.Server.AspNetCore;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace GameBox.Identity.Features.Tokens.Controllers;

/// <summary>
/// Конечные точки OpenID Connect (протокол обрабатывает OpenIddict, здесь — решения о том, кому и что выдать):
/// /connect/authorize — вход аккаунтом во всплывающем окне (Authorization Code + PKCE);
/// /connect/token — обмен кода, обновление токена и гостевой вход;
/// /connect/endsession — выход.
/// </summary>
[ApiExplorerSettings(IgnoreApi = true)]
public sealed class AuthorizationController(
    UserManager<ApplicationUser> users,
    SignInManager<ApplicationUser> signIn,
    PlayerPrincipalFactory principals,
    NickPolicy nicks,
    ILogger<AuthorizationController> logger) : Controller
{
    private const string ServerScheme = OpenIddictServerAspNetCoreDefaults.AuthenticationScheme;

    [HttpGet("~/connect/authorize")]
    [HttpPost("~/connect/authorize")]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> Authorize()
    {
        var request = HttpContext.GetOpenIddictServerRequest() ?? throw new InvalidOperationException("Нет запроса OpenID Connect");
        var session = await HttpContext.AuthenticateAsync(IdentityConstants.ApplicationScheme);
        var user = session.Succeeded ? await users.GetUserAsync(session.Principal) : null;
        if (user is null || !await signIn.CanSignInAsync(user))
        {
            // нет входа на стороне Identity — страница входа, после неё возврат сюда же
            return Challenge(new AuthenticationProperties { RedirectUri = Request.PathBase + Request.Path + QueryString.Create(
                Request.HasFormContentType ? Request.Form.ToList() : Request.Query.ToList()) }, IdentityConstants.ApplicationScheme);
        }
        return SignIn(principals.ForAccount(user, request.GetScopes()), ServerScheme);
    }

    [HttpPost("~/connect/token")]
    [IgnoreAntiforgeryToken]
    [Produces("application/json")]
    public async Task<IActionResult> Exchange()
    {
        var request = HttpContext.GetOpenIddictServerRequest() ?? throw new InvalidOperationException("Нет запроса OpenID Connect");

        if (request.IsAuthorizationCodeGrantType() || request.IsRefreshTokenGrantType())
        {
            var previous = (await HttpContext.AuthenticateAsync(ServerScheme)).Principal;
            var subject = previous?.GetClaim(Claims.Subject);
            if (previous is null || subject is null) return Reject(Errors.InvalidGrant, "Сессия недействительна");

            if (previous.GetClaim(PlayerClaims.PlayerType) == PlayerClaims.Guest)
            {
                return SignIn(principals.ForGuest(subject, previous.GetClaim(Claims.Name) ?? nicks.Generate(), previous.GetScopes()), ServerScheme);
            }
            // аккаунт мог быть удалён или заблокирован после выдачи токена
            var user = await users.FindByIdAsync(subject);
            if (user is null || !await signIn.CanSignInAsync(user)) return Reject(Errors.InvalidGrant, "Аккаунт недоступен, войдите заново");
            return SignIn(principals.ForAccount(user, previous.GetScopes()), ServerScheme);
        }

        if (request.GrantType == PlayerClaims.GuestGrantType)
        {
            var nick = nicks.Clean(request["nick"]?.ToString()) ?? nicks.Generate();
            var playerId = $"{PlayerClaims.GuestPrefix}{Guid.NewGuid():N}";
            logger.LogInformation("Гостевой вход {PlayerId}", playerId);
            return SignIn(principals.ForGuest(playerId, nick, request.GetScopes()), ServerScheme);
        }

        return Reject(Errors.UnsupportedGrantType, "Неподдерживаемый способ получения токена");
    }

    [HttpGet("~/connect/endsession")]
    [HttpPost("~/connect/endsession")]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> EndSession()
    {
        // завершается вход на Identity (cookie); OpenIddict вернёт на post_logout_redirect_uri клиента вместе со state,
        // без него — на страницу аккаунта
        await signIn.SignOutAsync();
        return SignOut(new AuthenticationProperties { RedirectUri = "/" }, ServerScheme);
    }

    private ForbidResult Reject(string error, string description) => Forbid(
        new AuthenticationProperties(new Dictionary<string, string?>
        {
            [OpenIddictServerAspNetCoreConstants.Properties.Error] = error,
            [OpenIddictServerAspNetCoreConstants.Properties.ErrorDescription] = description,
        }),
        ServerScheme);
}
