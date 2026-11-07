namespace GameBox.Identity.Features.Accounts.Dtos;

/// <summary>Новый пароль по одноразовой ссылке из письма.</summary>
public sealed class ResetPasswordRequest
{
    public string Email { get; set; } = "";

    public string Code { get; set; } = "";

    public string Password { get; set; } = "";

    public string ConfirmPassword { get; set; } = "";
}
