using GameBox.Server.Shared.Security;

namespace GameBox.Server.Features.Rooms.Dtos;

/// <summary>Билет на вход в комнату: короткоживущий подписанный токен с id комнаты, местом и игроком (ТЗ 7.2).</summary>
public sealed record Ticket(string RoomCode, int Seat, PlayerIdentity Player);
