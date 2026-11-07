namespace GameBox.Abstractions;

/// <summary>Метаданные игрового модуля: id, версия, режимы, число игроков, частоты.</summary>
/// <param name="Id">Идентификатор игры (часть URL и ключ таблиц лидеров).</param>
/// <param name="Version">Версия игры: попадает в протокол, матчи и логи ввода.</param>
/// <param name="Modes">Сетевые режимы, которые модуль умеет запускать в комнате.</param>
/// <param name="TickRate">Частота симуляции на сервере, тиков в секунду.</param>
/// <param name="SnapshotEvery">Снапшот рассылается каждые N тиков.</param>
public sealed record GameModuleInfo(
    string Id,
    string Version,
    IReadOnlyList<GameModeInfo> Modes,
    int TickRate,
    int SnapshotEvery);

/// <summary>Режим игры: сколько мест в комнате и какой режим таблиц лидеров.</summary>
public sealed record GameModeInfo(string Id, int Seats, bool Ranked);
