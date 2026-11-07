namespace GameBox.Server.Features.Results.Dtos;

/// <summary>Итог проверки соло-результата.</summary>
/// <param name="Accepted">Сервер воспроизвёл партию и получил заявленный итог.</param>
/// <param name="Stored">Результат записан в таблицу (только аккаунты).</param>
/// <param name="Improved">Это новый рекорд игрока.</param>
/// <param name="Score">Счёт, насчитанный сервером.</param>
/// <param name="Round">Достигнутый раунд.</param>
/// <param name="Best">Лучший результат игрока в таблице.</param>
/// <param name="Rank">Место игрока в таблице.</param>
/// <param name="Reason">Почему не принят или не сохранён (например, guest_not_stored, score_mismatch).</param>
public sealed record SoloResultDto(bool Accepted, bool Stored, bool Improved, int Score, int Round, long? Best, int? Rank, string? Reason);
