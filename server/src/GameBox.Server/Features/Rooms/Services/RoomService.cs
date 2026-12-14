using GameBox.Server.Features.Games.Services;
using GameBox.Server.Features.Rooms.Dtos;
using GameBox.Server.Features.Rooms.Mappers;
using GameBox.Server.Features.Rooms.Runtime;
using GameBox.Server.Shared.Errors;
using GameBox.Server.Shared.Options;
using GameBox.Server.Shared.Security;
using Microsoft.Extensions.Options;

namespace GameBox.Server.Features.Rooms.Services;

public sealed class RoomService(
    GameCatalog catalog,
    RoomRegistry rooms,
    TicketService tickets,
    ICurrentPlayer currentPlayer,
    IOptions<GameBoxOptions> options) : IRoomService
{
    public RoomTicketDto Create(CreateRoomRequest request)
    {
        var player = currentPlayer.Required;
        var found = catalog.FindMode(request.Game, request.Mode)
            ?? throw new NotFoundException(ErrorCodes.UnknownGame, "Такой игры или режима нет");
        if (rooms.ActiveRoomsOf(player.PlayerId) >= options.Value.MaxRoomsPerPlayer)
        {
            throw new TooManyRequestsException(ErrorCodes.TooManyRooms, "Слишком много открытых комнат: завершите одну из них");
        }
        var room = rooms.Create(found.Module, found.Mode, player);
        var seat = room.Reserve(player);
        return RoomMapper.ToTicketDto(room, tickets.Issue(room.Code, seat.Seat, player), seat.Seat, options.Value.RoomTtlSeconds);
    }

    public RoomDto Get(string code) => RoomMapper.ToDto(Find(code));

    public RoomTicketDto TakeSeat(string code)
    {
        var player = currentPlayer.Required;
        var room = Find(code);
        var seat = room.Reserve(player);
        if (!seat.Success)
        {
            throw seat.Error == ErrorCodes.RoomFull
                ? new ConflictException(ErrorCodes.RoomFull, "В комнате уже два игрока")
                : new ConflictException(ErrorCodes.RoomClosed, "Комната уже закрыта");
        }
        return RoomMapper.ToTicketDto(room, tickets.Issue(room.Code, seat.Seat, player), seat.Seat, options.Value.RoomTtlSeconds);
    }

    private Room Find(string code) =>
        (RoomRegistry.LooksLikeCode(code) ? rooms.Find(code) : null)
        ?? throw new NotFoundException(ErrorCodes.RoomNotFound, "Комната не найдена или срок приглашения истёк");
}
