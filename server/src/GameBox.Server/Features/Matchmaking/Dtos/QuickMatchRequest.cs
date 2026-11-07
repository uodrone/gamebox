namespace GameBox.Server.Features.Matchmaking.Dtos;

/// <summary>Встать в очередь быстрой игры.</summary>
/// <param name="Game">Игра.</param>
/// <param name="Mode">Сетевой режим.</param>
public sealed record QuickMatchRequest(string Game, string Mode);
