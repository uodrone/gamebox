namespace GameBox.Server.Features.Rooms.Dtos;

/// <summary>Место в комнате и билет для подключения к /ws.</summary>
/// <param name="Code">Код комнаты (часть ссылки-приглашения).</param>
/// <param name="Ticket">Билет: подписанный токен с комнатой, местом и игроком.</param>
/// <param name="Seat">Номер места.</param>
/// <param name="ExpiresAt">До какого момента комната ждёт игроков.</param>
public sealed record RoomTicketDto(string Code, string Ticket, int Seat, DateTimeOffset ExpiresAt);
