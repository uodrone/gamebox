namespace GameBox.Server.Features.Auth.Dtos;

/// <summary>Тестовый вход аккаунтом по нику (только сервер разработки, до появления Identity).</summary>
/// <param name="Nick">Ник: 2–24 символа; один и тот же ник — один и тот же игрок.</param>
public sealed record DevLoginRequest(string Nick);
