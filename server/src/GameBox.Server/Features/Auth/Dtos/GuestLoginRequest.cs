namespace GameBox.Server.Features.Auth.Dtos;

/// <summary>Гостевой вход.</summary>
/// <param name="Nick">Желаемый ник; если пустой или недопустимый — прежний ник гостя или сгенерированный.</param>
/// <param name="Token">
/// Прежний гостевой токен этого браузера, в том числе истёкший (до GuestRenewDays дней): гость продлевается
/// с тем же player_id. Недействительный токен не ошибка — выдаётся новый гость.
/// </param>
public sealed record GuestLoginRequest(string? Nick, string? Token = null);
