namespace GameBox.Server.Features.Matchmaking.Dtos;

/// <summary>Итог поиска соперника.</summary>
/// <param name="Status">matched — соперник найден; timeout — не найден за отведённое время (предложить игру с компьютером); cancelled — поиск отменён.</param>
/// <param name="Code">Код комнаты (если matched).</param>
/// <param name="Ticket">Билет для /ws (если matched).</param>
/// <param name="Seat">Место в комнате.</param>
public sealed record QuickMatchDto(string Status, string? Code, string? Ticket, int Seat);
