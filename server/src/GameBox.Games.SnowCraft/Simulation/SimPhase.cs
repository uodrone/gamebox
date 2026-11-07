namespace GameBox.Games.SnowCraft.Simulation;

/// <summary>Фаза партии (коды совпадают с PHASE_CODE в sim.js).</summary>
public enum SimPhase { Idle = 0, Playing = 1, RoundWon = 2, Lost = 3, Won = 4, MatchOver = 5 }
