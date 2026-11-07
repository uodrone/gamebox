namespace GameBox.Server.Features.Leaderboards.Dtos;

/// <summary>Какую таблицу читать: игра, режим, сезон, сколько строк топа и чью позицию найти.</summary>
public sealed record LeaderboardFilter(string Game, string Mode, string Season, int Limit, string? PlayerId);
