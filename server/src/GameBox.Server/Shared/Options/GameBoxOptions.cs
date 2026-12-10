namespace GameBox.Server.Shared.Options;

/// <summary>Настройки сервера (секция "GameBox", переменные окружения GameBox__*).</summary>
public sealed class GameBoxOptions
{
    public const string Section = "GameBox";

    /// <summary>Секрет подписи гостевых токенов и билетов (HS256). Только для этапа 2: дальше — JWKS от Identity.</summary>
    public string TokenSecret { get; set; } = "";

    /// <summary>Аудитория токенов игрока.</summary>
    public string Audience { get; set; } = "gamebox";

    /// <summary>
    /// Адрес Identity Server (issuer). Если задан, сервер принимает токены Identity и проверяет их локально
    /// по публичным ключам (JWKS), не обращаясь к Identity на каждый запрос (ТЗ 4).
    /// </summary>
    public string? IdentityAuthority { get; set; }

    /// <summary>Внутренний адрес Identity для загрузки метаданных и JWKS (например http://identity:8080/ в Docker). Пусто — IdentityAuthority.</summary>
    public string? IdentityInternalAddress { get; set; }

    /// <summary>Клиент платформы в Identity (публичный, Authorization Code + PKCE).</summary>
    public string IdentityClientId { get; set; } = "gamebox-web";

    /// <summary>Требовать HTTPS для метаданных Identity (выключается только в разработке).</summary>
    public bool IdentityRequireHttps { get; set; } = true;

    /// <summary>Разрешённые Origin для WebSocket и API (сайты-встройщики сюда не входят: игра живёт в iframe на домене платформы).</summary>
    public string[] AllowedOrigins { get; set; } = [];

    /// <summary>
    /// Зарегистрированные сайты-встройщики: публичный ключ сайта → разрешённые origin.
    /// По ключу из URL iframe сервер формирует заголовок frame-ancestors (ТЗ 6).
    /// </summary>
    public Dictionary<string, string[]> EmbedSites { get; set; } = [];

    /// <summary>Адреса для статики Frontend в разработке (config.json, origin игр).</summary>
    public FrontendOptions Frontend { get; set; } = new();

    /// <summary>Каталог со статикой Frontend для локальной разработки (в продакшене статика на VPS/CDN).</summary>
    public string? StaticRoot { get; set; }

    /// <summary>Текущий сезон таблиц лидеров.</summary>
    public string Season { get; set; } = "s1";

    /// <summary>
    /// Тестовый вход «как аккаунт» без Identity (POST /api/auth/dev-account). Только для разработки:
    /// включается лишь в окружении Development, чтобы проверять таблицы лидеров до этапа 3.
    /// </summary>
    public bool DevAccounts { get; set; }

    /// <summary>Дополнительные недопустимые слова в никах (к встроенному списку NickFilter).</summary>
    public string[] BlockedNickWords { get; set; } = [];

    /// <summary>Рекорды по нику без аккаунтов (отдельная версия игры без Identity).</summary>
    public NickScoresOptions NickScores { get; set; } = new();

    public int GuestTokenMinutes { get; set; } = 15;

    /// <summary>
    /// Сколько дней после истечения гостевой токен годится для продления с тем же player_id:
    /// один браузер — один гость, пока он заходит хотя бы раз в этот срок.
    /// </summary>
    public int GuestRenewDays { get; set; } = 30;
    public int RoomTtlSeconds { get; set; } = 600;
    public int ReconnectGraceSeconds { get; set; } = 30;
    public int HeartbeatTimeoutSeconds { get; set; } = 20;
    public int QuickMatchWaitSeconds { get; set; } = 15;
    public int MaxRoomsPerPlayer { get; set; } = 3;
    public int MaxConnectionsPerIp { get; set; } = 16;
    public int MaxMessageBytes { get; set; } = 4096;
    public int MaxMessagesPerSecond { get; set; } = 90;
}
