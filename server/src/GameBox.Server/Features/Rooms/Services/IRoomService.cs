using GameBox.Server.Features.Rooms.Dtos;

namespace GameBox.Server.Features.Rooms.Services;

/// <summary>Комнаты для игры с другом по ссылке (FR-2).</summary>
public interface IRoomService
{
    /// <summary>Создать комнату и занять в ней первое место.</summary>
    RoomTicketDto Create(CreateRoomRequest request);

    /// <summary>Сведения о комнате.</summary>
    RoomDto Get(string code);

    /// <summary>Занять место в комнате (повторный вызов тем же игроком вернёт его место). Ник нужен в режиме без авторизации: по нему сервер узнаёт игрока.</summary>
    RoomTicketDto TakeSeat(string code, string? nick);
}
