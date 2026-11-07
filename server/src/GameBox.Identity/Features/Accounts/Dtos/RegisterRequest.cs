namespace GameBox.Identity.Features.Accounts.Dtos;

/// <summary>Регистрация по e-mail.</summary>
public sealed class RegisterRequest
{
    public string Email { get; set; } = "";

    public string Nick { get; set; } = "";

    public string Password { get; set; } = "";

    public string ConfirmPassword { get; set; } = "";

    /// <summary>Отдельное согласие на хранение и обработку персональных данных (ТЗ 5).</summary>
    public bool Consent { get; set; }
}
