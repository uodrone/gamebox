namespace GameBox.Server.Shared.Errors;

/// <summary>Машинные коды ошибок: одинаковы в HTTP (ProblemDetails.code) и в WebSocket-протоколе.</summary>
public static class ErrorCodes
{
    public const string RoomNotFound = "room_not_found";
    public const string RoomFull = "room_full";
    public const string RoomClosed = "room_closed";
    public const string BadTicket = "bad_ticket";
    public const string BadOrigin = "bad_origin";
    public const string TooManyConnections = "too_many_connections";
    public const string RateLimited = "rate_limited";
    public const string ProtocolOutdated = "protocol_outdated";
    public const string Replaced = "replaced";
    /// <summary>Создатель вышел из комнаты до начала матча — комната закрыта.</summary>
    public const string OwnerLeft = "owner_left";
    public const string TooManyRooms = "too_many_rooms";
    public const string Unauthorized = "unauthorized";
    public const string UnknownGame = "unknown_game";
    public const string ValidationFailed = "validation_failed";
    public const string Conflict = "conflict";
    public const string Internal = "internal";
}
