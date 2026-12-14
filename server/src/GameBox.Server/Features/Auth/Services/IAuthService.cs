using GameBox.Server.Features.Auth.Dtos;

namespace GameBox.Server.Features.Auth.Services;

/// <summary>Выпуск гостевых токенов игрока.</summary>
public interface IAuthService
{
    AuthMethodsResponse GetMethods();

    LoginResponse LoginAsGuest(GuestLoginRequest request);
}
