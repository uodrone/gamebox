namespace GameBox.Identity.Features.Accounts.Dtos;

/// <summary>Запрос ссылки для сброса пароля.</summary>
public sealed class ForgotPasswordRequest
{
    public string Email { get; set; } = "";
}
