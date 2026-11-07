namespace GameBox.Abstractions;

/// <summary>Запрос на проверку результата: seed и лог ввода «тик, действие».</summary>
public sealed record VerifyRequest(string Mode, uint Seed, int EndTick, IReadOnlyList<int[]> Log, int ClaimedScore, int Version);
