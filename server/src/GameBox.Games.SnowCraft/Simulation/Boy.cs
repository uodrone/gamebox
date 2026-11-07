namespace GameBox.Games.SnowCraft.Simulation;

/// <summary>Мальчик любой стороны. У мальчиков людей Dx/Dy/Wait не используются.</summary>
public sealed class Boy
{
    public int Id { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public BoyState State { get; set; } = BoyState.Ready;
    public int Hits { get; set; }
    public int Power { get; set; }
    public int ChargeTicks { get; set; }
    public int Steps { get; set; }
    public int Dx { get; set; }
    public int Dy { get; set; }
    public int Wait { get; set; }
}
