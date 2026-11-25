namespace GameBox.Server.Features.NickScores.Dtos;

/// <summary>Таблица рекордов по нику.</summary>
/// <param name="Game">Игра.</param>
/// <param name="Season">Сезон (GameBox:Season; смена сезона начинает таблицу заново).</param>
/// <param name="Top">Лучшие ники по убыванию результата.</param>
/// <param name="Total">Сколько ников в таблице.</param>
public sealed record NickBoardDto(string Game, string Season, IReadOnlyList<NickBoardRowDto> Top, int Total);
