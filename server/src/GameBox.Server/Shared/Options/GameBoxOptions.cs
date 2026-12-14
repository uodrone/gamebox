namespace GameBox.Server.Shared.Options;

/// <summary>Настройки сервера (секция "GameBox", переменные окружения GameBox__*).</summary>
public sealed class GameBoxOptions
{
    public const string Section = "GameBox";

    /// <summary>Секрет подписи гостевых токенов и билетов комнат (HS256), не короче 32 символов.</summary>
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

    /// <summary>Адреса для статики Frontend в разработке (config.json, origin игр).</summary>
    public FrontendOptions Frontend { get; set; } = new();

    /// <summary>Каталог со статикой Frontend для локальной разработки (в продакшене статика на VPS/CDN).</summary>
    public string? StaticRoot { get; set; }

    /// <summary>Текущий сезон рекордов.</summary>
    public string Season { get; set; } = "s1";

    /// <summary>Дополнительные недопустимые слова в никах (к встроенному списку NickFilter).</summary>
    public string[] BlockedNickWords { get; set; } = [];

    /// <summary>Рекорды по нику без аккаунтов.</summary>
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
