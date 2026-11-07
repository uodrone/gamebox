namespace GameBox.Games.SnowCraft.Simulation;

/// <summary>Режим симуляции: соло против компьютера или дуэль двух людей.</summary>
public enum SimMode { Solo, Duel }

/// <summary>Сторона поля: P — справа-снизу (игрок), E — слева-сверху (компьютер или второй игрок).</summary>
public enum Side { P = 0, E = 1 }

/// <summary>Тип команды ввода (коды совпадают с CMD_CODE в sim.js).</summary>
public enum CommandType { Grab = 0, Move = 1, Release = 2, Cancel = 3 }

/// <summary>Фаза партии (коды совпадают с PHASE_CODE в sim.js).</summary>
public enum SimPhase { Idle = 0, Playing = 1, RoundWon = 2, Lost = 3, Won = 4, MatchOver = 5 }

/// <summary>Состояние мальчика (коды совпадают с STATE_CODE в sim.js).</summary>
public enum BoyState
{
    Ready = 1, Charging = 2, Throw = 3, Dazed = 4, Dead = 5,
    Walk = 6, Windup = 7, Cock = 8, Toss = 9, Ow = 10, Down = 11, Recover = 12,
}

/// <summary>Вид препятствия.</summary>
public enum ObstacleKind { Fort, BigTree, Tree }
