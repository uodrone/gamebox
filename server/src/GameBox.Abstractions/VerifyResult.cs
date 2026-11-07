namespace GameBox.Abstractions;

/// <summary>Результат проверки: принят ли результат и что насчитал сервер.</summary>
public sealed record VerifyResult(bool Accepted, int Score, int Round, string Phase, string? Reason);
