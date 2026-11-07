namespace GameBox.Games.SnowCraft.Simulation;

/// <summary>Команда ввода человека.</summary>
public readonly record struct InputCommand(Side Side, CommandType Type, int Index, int X, int Y);

/// <summary>Запись лога ввода: команда, применённая на тике Tick. В JSON — массив [тик, сторона, тип, индекс, x, y].</summary>
public readonly record struct InputRecord(int Tick, Side Side, CommandType Type, int Index, int X, int Y)
{
    public int[] ToArray() => [Tick, (int)Side, (int)Type, Index, X, Y];

    public static InputRecord FromArray(int[] row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (row.Length != 6) throw new ArgumentException("Запись лога должна содержать 6 чисел", nameof(row));
        if (row[1] is < 0 or > 1) throw new ArgumentException("Недопустимая сторона", nameof(row));
        if (row[2] is < 0 or > 3) throw new ArgumentException("Недопустимый тип команды", nameof(row));
        return new InputRecord(row[0], (Side)row[1], (CommandType)row[2], row[3], row[4], row[5]);
    }

    public InputCommand ToCommand() => new(Side, Type, Index, X, Y);
}

/// <summary>Запрос на повторный прогон партии.</summary>
public sealed record ReplayRequest(uint Seed, SimMode Mode, IReadOnlyList<InputRecord> Log, int EndTick);

/// <summary>Итог повторного прогона.</summary>
public sealed record ReplayResult(int Score, int Round, SimPhase Phase, int Tick, uint Hash, int WinsP, int WinsE);
