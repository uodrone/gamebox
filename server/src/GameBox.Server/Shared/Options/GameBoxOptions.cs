namespace GameBox.Server.Shared.Options;

/// <summary>Настройки сервера (секция "GameBox", переменные окружения GameBox__*).</summary>
public sealed class GameBoxOptions
{
    public const string Section = "GameBox";

    /// <summary>Секрет подписи гостевых токенов и билетов (HS256). Только для этапа 2: дальше — JWKS от Identity.</summary>
    public string TokenSecret { get; set; } = "";

    /// <summary>Аудитория токенов игрока.</summary>
    public string Audience { get; set; } = "gamebox";

    /// <summary>Разрешённые Origin для WebSocket и API (сайты-встройщики сюда не входят: игра живёт в iframe на домене платформы).</summary>
    public string[] AllowedOrigins { get; set; } = [];

    /// <summary>
    /// Зарегистрированные сайты-встройщики: публичный ключ сайта → разрешённые origin.
    /// По ключу из URL iframe сервер формирует заголовок frame-ancestors (ТЗ 6).
    /// </summary>
    public Dictionary<string, string[]> EmbedSites { get; set; } = [];

    /// <summary>Каталог со статикой Frontend для локальной разработки (в продакшене статика на VPS/CDN).</summary>
    public string? StaticRoot { get; set; }

    /// <summary>Текущий сезон таблиц лидеров.</summary>
    public string Season { get; set; } = "s1";

    /// <summary>
    /// Тестовый вход «как аккаунт» без Identity (POST /api/auth/dev-account). Только для разработки:
    /// включается лишь в окружении Development, чтобы проверять таблицы лидеров до этапа 3.
    /// </summary>
    public bool DevAccounts { get; set; }

    public int GuestTokenMinutes { get; set; } = 15;
    public int RoomTtlSeconds { get; set; } = 600;
    public int ReconnectGraceSeconds { get; set; } = 30;
    public int HeartbeatTimeoutSeconds { get; set; } = 20;
    public int QuickMatchWaitSeconds { get; set; } = 15;
    public int MaxRoomsPerPlayer { get; set; } = 3;
    public int MaxConnectionsPerIp { get; set; } = 16;
    public int MaxMessageBytes { get; set; } = 4096;
    public int MaxMessagesPerSecond { get; set; } = 90;
}
