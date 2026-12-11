namespace GameBox.Server.Features.Rooms.Dtos;

/// <summary>Создать комнату для игры с другом по ссылке.</summary>
/// <param name="Game">Идентификатор игры, например snowcraft.</param>
/// <param name="Mode">Сетевой режим, например duel.</param>
/// <param name="Nick">Ник игрока. В режиме без авторизации по нему сервер узнаёт игрока вместо токена.</param>
public sealed record CreateRoomRequest(string Game, string Mode, string? Nick);
