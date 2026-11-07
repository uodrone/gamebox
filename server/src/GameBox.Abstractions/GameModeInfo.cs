namespace GameBox.Abstractions;

/// <summary>Режим игры: сколько мест в комнате и какой режим таблиц лидеров.</summary>
public sealed record GameModeInfo(string Id, int Seats, bool Ranked);
