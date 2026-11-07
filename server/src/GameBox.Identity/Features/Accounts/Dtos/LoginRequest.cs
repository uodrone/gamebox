namespace GameBox.Identity.Features.Accounts.Dtos;

/// <summary>Вход по e-mail и паролю.</summary>
public sealed class LoginRequest
{
    public string Email { get; set; } = "";

    public string Password { get; set; } = "";
}
