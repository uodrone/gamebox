namespace GameBox.Server.Features.Leaderboards.Dtos;

/// <summary>Таблица лидеров: топ N и позиция текущего игрока (ТЗ FR-4).</summary>
/// <param name="Game">Игра.</param>
/// <param name="Mode">Режим: solo — очки, duel — победы.</param>
/// <param name="Season">Сезон.</param>
/// <param name="Total">Всего игроков в таблице.</param>
/// <param name="Top">Первые строки таблицы.</param>
/// <param name="Me">Позиция текущего игрока (null — гость или ещё нет в таблице).</param>
public sealed record LeaderboardDto(string Game, string Mode, string Season, int Total, IReadOnlyList<LeaderboardRowDto> Top, LeaderboardRowDto? Me);
