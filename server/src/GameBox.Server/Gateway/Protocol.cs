using System.Text.Json;

namespace GameBox.Server.Gateway;

/// <summary>
/// Платформенная обёртка сообщений (ТЗ 9): { t: тип, v: версия протокола, room: код комнаты, d: полезная нагрузка игры }.
/// Платформенные типы: welcome, lobby, countdown, start, snap, end, pong, err, bye. Игровые — на усмотрение модуля.
/// Клиент → сервер: ping, ready, in (ввод), leave.
/// </summary>
public static class Protocol
{
    public const int Version = 1;

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static byte[] Encode(string type, string room, object? payload) =>
        JsonSerializer.SerializeToUtf8Bytes(new Envelope(type, Version, room, payload), Json);

    private sealed record Envelope(string T, int V, string Room, object? D);

    /// <summary>Коды ошибок, которые клиент показывает понятным текстом.</summary>
    public static class Errors
    {
        public const string RoomNotFound = "room_not_found";
        public const string RoomFull = "room_full";
        public const string RoomClosed = "room_closed";
        public const string BadTicket = "bad_ticket";
        public const string BadOrigin = "bad_origin";
        public const string TooManyConnections = "too_many_connections";
        public const string RateLimited = "rate_limited";
        public const string Replaced = "replaced";
        public const string TooManyRooms = "too_many_rooms";
        public const string Unauthorized = "unauthorized";
    }
}
