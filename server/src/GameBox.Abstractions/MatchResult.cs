namespace GameBox.Abstractions;

/// <summary>Итог матча: победитель (номер места) или ничья, данные для таблиц и истории.</summary>
public sealed record MatchResult(int? WinnerSeat, IReadOnlyList<int> Scores, int Ticks, string GameVersion);
