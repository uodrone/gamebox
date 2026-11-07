namespace GameBox.Server.Features.Auth.Dtos;

/// <summary>Доступные способы входа.</summary>
/// <param name="Guest">Гостевой вход.</param>
/// <param name="DevAccount">Тестовый вход аккаунтом (только сервер разработки).</param>
/// <param name="Identity">Адрес Identity Server: если задан, клиент получает токены там (гость, e-mail, Google).</param>
/// <param name="ClientId">Идентификатор клиента платформы в Identity.</param>
public sealed record AuthMethodsResponse(bool Guest, bool DevAccount, string? Identity, string? ClientId);
