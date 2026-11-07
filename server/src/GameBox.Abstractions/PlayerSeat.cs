using System.Text.Json;

namespace GameBox.Abstractions;

/// <summary>Место игрока в комнате.</summary>
/// <param name="Seat">Номер места, 0..Seats-1.</param>
public sealed record PlayerSeat(int Seat, string PlayerId, string Nick, bool IsGuest);
