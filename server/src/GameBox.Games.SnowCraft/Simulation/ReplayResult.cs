namespace GameBox.Games.SnowCraft.Simulation;

/// <summary>Итог повторного прогона.</summary>
public sealed record ReplayResult(int Score, int Round, SimPhase Phase, int Tick, uint Hash, int WinsP, int WinsE);
