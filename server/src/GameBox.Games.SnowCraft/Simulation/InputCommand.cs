namespace GameBox.Games.SnowCraft.Simulation;

/// <summary>Команда ввода человека.</summary>
public readonly record struct InputCommand(Side Side, CommandType Type, int Index, int X, int Y);
