namespace GameBox.Server.Features.Leaderboards.Dtos;

/// <summary>Строка таблицы лидеров.</summary>
/// <param name="Rank">Место (с единицы).</param>
/// <param name="Nick">Ник игрока.</param>
/// <param name="Value">Очки (соло) или победы (дуэль).</param>
/// <param name="AchievedAt">Когда достигнуто значение: при равенстве выше тот, кто раньше.</param>
/// <param name="IsMe">Строка текущего игрока.</param>
public sealed record LeaderboardRowDto(int Rank, string Nick, long Value, DateTimeOffset AchievedAt, bool IsMe);
