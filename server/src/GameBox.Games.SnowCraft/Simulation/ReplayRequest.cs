namespace GameBox.Games.SnowCraft.Simulation;

/// <summary>Запрос на повторный прогон партии.</summary>
public sealed record ReplayRequest(uint Seed, SimMode Mode, IReadOnlyList<InputRecord> Log, int EndTick);
