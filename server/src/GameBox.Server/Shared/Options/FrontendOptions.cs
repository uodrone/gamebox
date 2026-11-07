namespace GameBox.Server.Shared.Options;

/// <summary>
/// Адреса для статики Frontend в разработке (секция GameBox:Frontend): их получает config.json страниц.
/// В продакшене тот же файл собирает Caddy из переменных окружения.
/// </summary>
public sealed class FrontendOptions
{
    /// <summary>Адрес API сервера игр для страниц игр; пусто — тот же origin, что у страницы.</summary>
    public string? Api { get; set; }

    /// <summary>Игра → адрес её страницы на собственном origin (ТЗ 6), например snowcraft → http://snowcraft.localhost:5080/.</summary>
    public Dictionary<string, string> Games { get; set; } = [];
}
