namespace GameBox.Server.Features.Privacy.Dtos;

/// <summary>Что было стёрто: записи таблиц, логи соло-прогонов, обезличенные места в матчах.</summary>
public sealed record PlayerErasureResult(int LeaderboardEntries, int InputLogs, int MatchSeats);
