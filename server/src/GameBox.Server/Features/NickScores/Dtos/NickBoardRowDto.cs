namespace GameBox.Server.Features.NickScores.Dtos;

/// <summary>Строка таблицы рекордов.</summary>
/// <param name="Rank">Место.</param>
/// <param name="Nick">Ник.</param>
/// <param name="Value">Очки.</param>
/// <param name="Round">Достигнутый раунд.</param>
/// <param name="AchievedAt">Когда установлен рекорд.</param>
public sealed record NickBoardRowDto(int Rank, string Nick, long Value, int Round, DateTimeOffset AchievedAt);
