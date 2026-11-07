namespace GameBox.Server.Features.Results.Dtos;

/// <summary>Соло-прогон на серверную проверку: сервер повторяет партию по seed и логу ввода.</summary>
/// <param name="Game">Игра.</param>
/// <param name="Seed">Seed симуляции.</param>
/// <param name="EndTick">Тик окончания партии.</param>
/// <param name="Log">Лог ввода: записи [тик, сторона, тип, индекс, x, y].</param>
/// <param name="Score">Заявленный счёт.</param>
/// <param name="Version">Версия симуляции клиента.</param>
public sealed record SoloResultRequest(string Game, uint Seed, int EndTick, int[][] Log, int Score, int Version);
