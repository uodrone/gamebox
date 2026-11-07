namespace GameBox.Games.SnowCraft.Simulation;

/// <summary>
/// Детерминированный генератор mulberry32 — побитово совпадает с rng.js.
/// </summary>
public sealed class Rng(uint seed)
{
    public uint S { get; set; } = seed;

    /// <summary>Следующее 32-битное беззнаковое число.</summary>
    public uint Next32()
    {
        unchecked
        {
            S += 0x6d2b79f5u;
            uint t = S;
            t = (t ^ (t >> 15)) * (t | 1u);
            t ^= t + (t ^ (t >> 7)) * (t | 61u);
            return t ^ (t >> 14);
        }
    }

    /// <summary>Целое число в диапазоне [a, b] включительно.</summary>
    public int Int(int a, int b) => a + (int)(Next32() % (uint)(b - a + 1));
}
