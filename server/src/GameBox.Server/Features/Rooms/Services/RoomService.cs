using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using GameBox.Server.Features.Games.Services;
using GameBox.Server.Features.Rooms.Dtos;
using GameBox.Server.Features.Rooms.Mappers;
using GameBox.Server.Features.Rooms.Runtime;
using GameBox.Server.Shared.Errors;
using GameBox.Server.Shared.Options;
using GameBox.Server.Shared.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace GameBox.Server.Features.Rooms.Services;

public sealed class RoomService(
    GameCatalog catalog,
    RoomRegistry rooms,
    TicketService tickets,
    ICurrentPlayer currentPlayer,
    IOptions<GameBoxOptions> options,
    IHttpContextAccessor http) : IRoomService
{
    public RoomTicketDto Create(CreateRoomRequest request)
    {
        var player = ResolvePlayer(request.Nick);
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

    public RoomTicketDto TakeSeat(string code, string? nick)
    {
        var player = ResolvePlayer(nick);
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

    /// <summary>
    /// Игрок текущего запроса. Если авторизация выключена (OpenAccess), токен можно не присылать:
    /// игрок определяется по IP, ник — из запроса или серверной сессии (если был).
    /// </summary>
    private PlayerIdentity ResolvePlayer(string? nick)
    {
        if (currentPlayer.Player is { } player)
        {
            return !player.IsGuest || string.IsNullOrWhiteSpace(nick)
                ? player
                : player with { Nick = CleanNick(nick) ?? player.Nick };
        }
        var ip = http.HttpContext?.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var clean = CleanNick(nick) ?? "Гость";
        var digest = SHA256.HashData(Encoding.UTF8.GetBytes("gamebox-open:" + ip + ":" + clean));
        var id = "anon-" + Convert.ToHexString(digest[..8]).ToLowerInvariant();
        return new PlayerIdentity(id, clean, true);
    }

    private static string? CleanNick(string? nick)
    {
        if (string.IsNullOrWhiteSpace(nick)) return null;
        var s = nick.Trim();
        return s.Length is >= 2 and <= 24 && Regex.IsMatch(s, @"^[\p{L}\d _\-.]+$") ? s : null;
    }

    private Room Find(string code) =>
        (RoomRegistry.LooksLikeCode(code) ? rooms.Find(code) : null)
        ?? throw new NotFoundException(ErrorCodes.RoomNotFound, "Комната не найдена или срок приглашения истёк");
}
