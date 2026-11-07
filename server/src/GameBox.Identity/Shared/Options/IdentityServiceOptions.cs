namespace GameBox.Identity.Shared.Options;

/// <summary>Настройки Identity (секция "Identity", переменные окружения Identity__*).</summary>
public sealed class IdentityServiceOptions
{
    public const string Section = "Identity";

    /// <summary>Внешний адрес Identity (issuer токенов), например https://id.example.ru/.</summary>
    public string? Issuer { get; set; }

    /// <summary>Аудитория access-токенов: сервер игр проверяет её у каждого токена.</summary>
    public string GameAudience { get; set; } = "gamebox";

    /// <summary>Публичный клиент платформы (Authorization Code + PKCE и гостевой вход).</summary>
    public string WebClientId { get; set; } = "gamebox-web";

    /// <summary>Разрешённые redirect URI клиента: страница-обработчик входа на домене платформы.</summary>
    public string[] RedirectUris { get; set; } = [];

    /// <summary>Куда возвращаться после выхода.</summary>
    public string[] PostLogoutRedirectUris { get; set; } = [];

    /// <summary>Origin страниц платформы, которым разрешены запросы к /connect/token (CORS).</summary>
    public string[] AllowedOrigins { get; set; } = [];

    /// <summary>Время жизни access-токена (ТЗ: 15 минут) и refresh-токена.</summary>
    public int AccessTokenMinutes { get; set; } = 15;

    public int RefreshTokenDays { get; set; } = 30;

    /// <summary>Путь к PEM-файлу RSA-ключа подписи токенов (продакшен). Пусто — временный ключ разработки.</summary>
    public string? SigningKeyPath { get; set; }

    /// <summary>Путь к PEM-файлу RSA-ключа шифрования служебных токенов (коды авторизации, refresh).</summary>
    public string? EncryptionKeyPath { get; set; }

    /// <summary>Папка ключей Data Protection (cookie входа, коды из писем). Пусто — ключи в профиле пользователя.</summary>
    public string? DataProtectionPath { get; set; }

    /// <summary>Внутренний адрес GameBoxServer для служебных вызовов (удаление данных игрока), например http://gamebox:8080/. Пусто — задания копятся.</summary>
    public string? GameBoxInternalUrl { get; set; }

    /// <summary>Как часто проверять недоставленные задания на удаление данных, секунд.</summary>
    public int ErasureIntervalSeconds { get; set; } = 15;

    /// <summary>Адрес политики обработки персональных данных (ссылка на странице регистрации).</summary>
    public string PrivacyPolicyUrl { get; set; } = "/Privacy";
}
