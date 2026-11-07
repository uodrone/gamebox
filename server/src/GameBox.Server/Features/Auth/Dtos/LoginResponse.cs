namespace GameBox.Server.Features.Auth.Dtos;

/// <summary>Выданный токен игрока.</summary>
/// <param name="Token">JWT для заголовка Authorization: Bearer.</param>
/// <param name="PlayerId">Идентификатор игрока (claim sub).</param>
/// <param name="Nick">Ник игрока.</param>
/// <param name="ExpiresAt">Когда токен истекает.</param>
/// <param name="IsGuest">Гость (результаты не попадают в таблицы) или аккаунт.</param>
public sealed record LoginResponse(string Token, string PlayerId, string Nick, DateTimeOffset ExpiresAt, bool IsGuest);
