namespace GameBox.Server.Features.NickScores.Dtos;

/// <summary>Итог сохранения результата по нику.</summary>
/// <param name="Accepted">Сервер воспроизвёл партию и получил заявленный итог.</param>
/// <param name="Stored">Результат записан (ник не скрыт администратором).</param>
/// <param name="Improved">Это новый рекорд ника.</param>
/// <param name="Nick">Ник после очистки пробелов.</param>
/// <param name="Score">Счёт, насчитанный сервером.</param>
/// <param name="Round">Достигнутый раунд.</param>
/// <param name="Best">Лучший результат ника.</param>
/// <param name="Rank">Место ника в таблице (нет, если у ника 0 очков).</param>
/// <param name="Reason">Почему не принят или не сохранён (score_mismatch, nick_blocked…).</param>
public sealed record NickScoreResultDto(bool Accepted, bool Stored, bool Improved, string Nick, int Score, int Round, long? Best, int? Rank, string? Reason);
