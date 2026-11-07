namespace GameBox.Abstractions;

/// <summary>Итог матча: победитель (номер места) или ничья, данные для таблиц и истории.</summary>
public sealed record MatchResult(int? WinnerSeat, IReadOnlyList<int> Scores, int Ticks, string GameVersion);

/// <summary>Запрос на проверку результата: seed и лог ввода «тик, действие».</summary>
public sealed record VerifyRequest(string Mode, uint Seed, int EndTick, IReadOnlyList<int[]> Log, int ClaimedScore, int Version);

/// <summary>Результат проверки: принят ли результат и что насчитал сервер.</summary>
public sealed record VerifyResult(bool Accepted, int Score, int Round, string Phase, string? Reason);
