namespace GameBox.Games.SnowCraft.Simulation;

/// <summary>Препятствие: эллипс следа на земле с полуосями Rx, Ry.</summary>
public sealed class Obstacle
{
    public ObstacleKind Kind { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public int Rx { get; set; }
    public int Ry { get; set; }
}
