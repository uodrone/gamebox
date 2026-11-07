using GameBox.Server.Shared.Errors;

namespace GameBox.Server.Features.Rooms.Runtime;

/// <summary>Результат попытки занять место.</summary>
public readonly record struct SeatReservation(bool Success, int Seat, string? Error)
{
    public static SeatReservation Ok(int seat) => new(true, seat, null);
    public static readonly SeatReservation Full = new(false, -1, ErrorCodes.RoomFull);
    public static readonly SeatReservation Closed = new(false, -1, ErrorCodes.RoomClosed);
}
