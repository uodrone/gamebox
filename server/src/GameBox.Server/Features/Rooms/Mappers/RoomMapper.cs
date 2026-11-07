using GameBox.Server.Features.Rooms.Dtos;
using GameBox.Server.Features.Rooms.Runtime;

namespace GameBox.Server.Features.Rooms.Mappers;

public static class RoomMapper
{
    public static RoomDto ToDto(Room room) =>
        new(room.Code, room.GameId, room.Mode.Id, room.Status.ToString().ToLowerInvariant(), room.SeatedPlayers().Count, room.Mode.Seats);

    public static RoomTicketDto ToTicketDto(Room room, string ticket, int seat, int roomTtlSeconds) =>
        new(room.Code, ticket, seat, room.CreatedAt.AddSeconds(roomTtlSeconds));
}
