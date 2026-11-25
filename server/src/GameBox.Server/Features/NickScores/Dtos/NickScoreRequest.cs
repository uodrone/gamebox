using GameBox.Server.Features.Results.Dtos;

namespace GameBox.Server.Features.NickScores.Dtos;

/// <summary>Соло-прогон с ником: сервер повторяет партию и записывает лучший результат ника.</summary>
/// <param name="Nick">Ник, под которым сохранить результат (2–24 символа: буквы, цифры, пробел, _ - .).</param>
/// <param name="Run">Прогон: seed, лог ввода и заявленный счёт.</param>
public sealed record NickScoreRequest(string Nick, SoloResultRequest Run);
