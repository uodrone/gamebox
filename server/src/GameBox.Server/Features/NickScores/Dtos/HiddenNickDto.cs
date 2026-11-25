namespace GameBox.Server.Features.NickScores.Dtos;

/// <summary>Скрытый администратором ник.</summary>
/// <param name="Nick">Ник.</param>
/// <param name="Value">Его рекорд (0 — ник запрещён заранее).</param>
/// <param name="HiddenAt">Когда скрыт.</param>
public sealed record HiddenNickDto(string Nick, long Value, DateTimeOffset? HiddenAt);
