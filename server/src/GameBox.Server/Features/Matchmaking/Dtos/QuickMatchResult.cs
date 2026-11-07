namespace GameBox.Server.Features.Matchmaking.Dtos;

/// <summary>Итог ожидания в очереди: билет в комнату или таймаут (тогда клиент предлагает бота).</summary>
public sealed record QuickMatchResult(string? RoomCode, string? Ticket, int Seat, bool TimedOut, bool Cancelled);
