namespace GameBox.Identity.Features.Accounts.Dtos;

/// <summary>Смена пароля (с текущим) или первый пароль для аккаунта, созданного через Google (текущего нет).</summary>
public sealed class ChangePasswordRequest
{
    public string CurrentPassword { get; set; } = "";

    public string Password { get; set; } = "";

    public string ConfirmPassword { get; set; } = "";
}
