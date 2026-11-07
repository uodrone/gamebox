namespace GameBox.Server.Features.Leaderboards.Dtos;

/// <summary>Итог учёта соло-результата: стал ли он лучшим и каков лучший результат игрока.</summary>
public sealed record SoloScoreOutcome(bool Improved, long Best);
