namespace GameBox.Server.Features.Rooms.Dtos;

/// <summary>Сведения о комнате (без игроков и билетов).</summary>
/// <param name="Code">Код комнаты.</param>
/// <param name="Game">Игра.</param>
/// <param name="Mode">Режим.</param>
/// <param name="Status">waiting, lobby, countdown, running, finished.</param>
/// <param name="SeatsTaken">Занято мест.</param>
/// <param name="Seats">Всего мест.</param>
public sealed record RoomDto(string Code, string Game, string Mode, string Status, int SeatsTaken, int Seats);
