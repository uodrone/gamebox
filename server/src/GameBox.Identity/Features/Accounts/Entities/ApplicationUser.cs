using Microsoft.AspNetCore.Identity;

namespace GameBox.Identity.Features.Accounts.Entities;

/// <summary>Аккаунт игрока. Id попадает в токены как sub — по нему сервер игр связывает свои данные.</summary>
public sealed class ApplicationUser : IdentityUser
{
    /// <summary>Ник, который видят другие игроки (claim name).</summary>
    public string Nick { get; set; } = "";

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Когда дано согласие на хранение и обработку персональных данных (ТЗ 5).</summary>
    public DateTimeOffset ConsentGivenAt { get; set; }

    /// <summary>Версия политики обработки данных, с которой согласился пользователь.</summary>
    public string ConsentVersion { get; set; } = "";
}
