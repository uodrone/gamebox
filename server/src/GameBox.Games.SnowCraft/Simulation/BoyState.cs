namespace GameBox.Games.SnowCraft.Simulation;

/// <summary>Состояние мальчика (коды совпадают с STATE_CODE в sim.js).</summary>
public enum BoyState
{
    Ready = 1, Charging = 2, Throw = 3, Dazed = 4, Dead = 5,
    Walk = 6, Windup = 7, Cock = 8, Toss = 9, Ow = 10, Down = 11, Recover = 12,
}
