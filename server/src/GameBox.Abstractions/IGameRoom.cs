using System.Text.Json;

namespace GameBox.Abstractions;

/// <summary>
/// Матч внутри комнаты. Все методы вызываются из одного потока цикла комнаты,
/// поэтому реализация может не заботиться о синхронизации.
/// </summary>
public interface IGameRoom
{
    /// <summary>Игрок занял место (или вернулся после обрыва).</summary>
    void OnJoin(PlayerSeat player);

    /// <summary>Игрок ушёл окончательно (вышел сам или истёк grace-период).</summary>
    void OnLeave(PlayerSeat player);

    /// <summary>Ввод игрока. Модуль сам проверяет допустимость действий (сервер не доверяет клиенту).</summary>
    void OnInput(PlayerSeat player, JsonElement input);

    /// <summary>Запуск матча (оба игрока готовы).</summary>
    void Start();

    /// <summary>Один шаг симуляции с фиксированным шагом 1 / TickRate.</summary>
    void Tick();

    /// <summary>
    /// Снапшот для рассылки клиентам. Платформа сериализует его в MessagePack: массивы чисел и строк пишутся как есть,
    /// поэтому для трафика выгоднее позиционные массивы, а не объекты с именами полей.
    /// </summary>
    object GetSnapshot();

    /// <summary>
    /// Ближайший снапшот должен быть полным (подключился или вернулся игрок): модуль, который ради трафика
    /// не повторяет редко меняющиеся данные в каждом снапшоте, включает их снова.
    /// </summary>
    void RequestFullSnapshot()
    {
    }

    /// <summary>Итог матча, когда он закончен; иначе null.</summary>
    MatchResult? GetResult();
}
