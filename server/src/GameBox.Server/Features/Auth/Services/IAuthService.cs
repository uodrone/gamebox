using GameBox.Server.Features.Auth.Dtos;

namespace GameBox.Server.Features.Auth.Services;

/// <summary>Выпуск токенов игрока (этап 2: гостевые и тестовые; этап 3 — Identity Server).</summary>
public interface IAuthService
{
    AuthMethodsResponse GetMethods();

    LoginResponse LoginAsGuest(GuestLoginRequest request);

    LoginResponse LoginAsDevAccount(DevLoginRequest request);
}
