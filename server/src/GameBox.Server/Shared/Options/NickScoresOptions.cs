namespace GameBox.Server.Shared.Options;

/// <summary>
/// Рекорды по нику (секция GameBox:NickScores): игрок после соло-партии вводит ник, сервер проверяет партию повтором
/// и записывает лучший результат ника. Для отдельной версии игры без аккаунтов; на платформе выключено.
/// </summary>
public sealed class NickScoresOptions
{
    /// <summary>Включить эндпоинты /api/v1/nick-scores. Выключено — 404.</summary>
    public bool Enabled { get; set; }

    /// <summary>Токен администратора для скрытия ников (заголовок X-Admin-Token). Пусто — администрирование выключено.</summary>
    public string AdminToken { get; set; } = "";
}
