namespace GameBox.Server.Features.Auth.Dtos;

/// <summary>Доступные способы входа.</summary>
/// <param name="Guest">Гостевой вход.</param>
/// <param name="DevAccount">Тестовый вход аккаунтом (только сервер разработки).</param>
public sealed record AuthMethodsResponse(bool Guest, bool DevAccount);
