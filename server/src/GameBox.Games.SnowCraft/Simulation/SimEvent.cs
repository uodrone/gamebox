namespace GameBox.Games.SnowCraft.Simulation;

/// <summary>Событие симуляции для эффектов и звука. Value — сила, число попаданий, изменение счёта или номер раунда.</summary>
public sealed record SimEvent(string Type, Side? Side, int X, int Y, int Value);
