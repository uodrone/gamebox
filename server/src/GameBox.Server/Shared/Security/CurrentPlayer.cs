namespace GameBox.Server.Shared.Security;

/// <summary>Игрок текущего HTTP-запроса из ClaimsPrincipal.</summary>
public sealed class CurrentPlayer(IHttpContextAccessor http) : ICurrentPlayer
{
    public PlayerIdentity? Player =>
        http.HttpContext?.User is { Identity.IsAuthenticated: true } user ? PlayerIdentity.FromPrincipal(user) : null;

    public PlayerIdentity Required =>
        Player ?? throw new InvalidOperationException("Эндпоинт без [Authorize] обратился к обязательному игроку");
}
