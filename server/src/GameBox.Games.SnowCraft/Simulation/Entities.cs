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

/// <summary>Препятствие: эллипс следа на земле с полуосями Rx, Ry.</summary>
public sealed class Obstacle
{
    public ObstacleKind Kind { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public int Rx { get; set; }
    public int Ry { get; set; }
}

/// <summary>Точка сцены (для констант конфигурации).</summary>
public readonly record struct StagePoint(int X, int Y);

/// <summary>Событие симуляции для эффектов и звука. Value — сила, число попаданий, изменение счёта или номер раунда.</summary>
public sealed record SimEvent(string Type, Side? Side, int X, int Y, int Value);
