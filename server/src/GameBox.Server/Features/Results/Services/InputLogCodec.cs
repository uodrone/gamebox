using System.IO.Compression;

namespace GameBox.Server.Features.Results.Services;

/// <summary>
/// Компактная запись лога ввода (ТЗ 11: «сжатый лог»): записи [тик, сторона, тип, индекс, x, y]
/// → дельта тика и координат, varint с zigzag → Brotli. На типичном логе в 8–15 раз меньше JSON.
/// </summary>
public static class InputLogCodec
{
    private const byte FormatVersion = 1;

    public static byte[] Encode(IReadOnlyList<int[]> log)
    {
        using var raw = new MemoryStream();
        raw.WriteByte(FormatVersion);
        WriteVar(raw, (uint)log.Count);
        int lastTick = 0, lastX = 0, lastY = 0;
        foreach (var row in log)
        {
            if (row.Length != 6) throw new ArgumentException("Запись лога должна содержать 6 чисел", nameof(log));
            WriteVar(raw, ZigZag(row[0] - lastTick));
            WriteVar(raw, (uint)((row[1] & 1) | ((row[2] & 3) << 1) | ((row[3] & 0x1F) << 3)));
            WriteVar(raw, ZigZag(row[4] - lastX));
            WriteVar(raw, ZigZag(row[5] - lastY));
            lastTick = row[0];
            lastX = row[4];
            lastY = row[5];
        }
        using var packed = new MemoryStream();
        using (var brotli = new BrotliStream(packed, CompressionLevel.Optimal, leaveOpen: true))
        {
            raw.Position = 0;
            raw.CopyTo(brotli);
        }
        return packed.ToArray();
    }

    public static List<int[]> Decode(byte[] data)
    {
        using var input = new BrotliStream(new MemoryStream(data), CompressionMode.Decompress);
        using var raw = new MemoryStream();
        input.CopyTo(raw);
        raw.Position = 0;
        if (raw.ReadByte() != FormatVersion) throw new InvalidDataException("Неизвестный формат лога ввода");
        var count = (int)ReadVar(raw);
        var log = new List<int[]>(count);
        int tick = 0, x = 0, y = 0;
        for (var i = 0; i < count; i++)
        {
            tick += UnZigZag(ReadVar(raw));
            var packed = ReadVar(raw);
            x += UnZigZag(ReadVar(raw));
            y += UnZigZag(ReadVar(raw));
            log.Add([tick, (int)(packed & 1), (int)((packed >> 1) & 3), (int)(packed >> 3), x, y]);
        }
        return log;
    }

    private static uint ZigZag(int v) => (uint)((v << 1) ^ (v >> 31));

    private static int UnZigZag(uint v) => (int)(v >> 1) ^ -(int)(v & 1);

    private static void WriteVar(Stream s, uint v)
    {
        while (v >= 0x80)
        {
            s.WriteByte((byte)(v | 0x80));
            v >>= 7;
        }
        s.WriteByte((byte)v);
    }

    private static uint ReadVar(Stream s)
    {
        uint result = 0;
        for (var shift = 0; shift < 35; shift += 7)
        {
            var b = s.ReadByte();
            if (b < 0) throw new InvalidDataException("Лог ввода обрезан");
            result |= (uint)(b & 0x7F) << shift;
            if ((b & 0x80) == 0) return result;
        }
        throw new InvalidDataException("Повреждённое число в логе ввода");
    }
}
