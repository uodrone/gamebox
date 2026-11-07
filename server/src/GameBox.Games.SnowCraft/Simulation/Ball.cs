namespace GameBox.Games.SnowCraft.Simulation;

/// <summary>Снежок в полёте.</summary>
public sealed class Ball
{
    public int Id { get; set; }
    public Side Owner { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public int Dx { get; set; }
    public int Dy { get; set; }
    public int Power { get; set; }
    public int Range { get; set; }
    public int Steps { get; set; }
}
