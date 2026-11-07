using System.Buffers;
using System.Collections;
using System.Text.Json;
using MessagePack;

namespace GameBox.Server.Features.Gateway.Services;

/// <summary>
/// Запись полезной нагрузки сообщений в MessagePack. Снапшоты модулей — массивы чисел и строк, они пишутся напрямую;
/// прочие объекты (DTO, анонимные типы) сначала приводятся к JSON-модели System.Text.Json, чтобы имена полей
/// были теми же, что и в JSON (camelCase), без атрибутов MessagePack в модулях.
/// </summary>
public static class WireEncoder
{
    private const int MaxDepth = 32;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static byte[] Encode(object? value)
    {
        var buffer = new ArrayBufferWriter<byte>(256);
        var writer = new MessagePackWriter(buffer);
        Write(ref writer, value, 0);
        writer.Flush();
        return buffer.WrittenSpan.ToArray();
    }

    public static void Write(ref MessagePackWriter w, object? value, int depth)
    {
        if (depth > MaxDepth) throw new InvalidOperationException("Слишком глубокая вложенность сообщения");
        switch (value)
        {
            case null: w.WriteNil(); break;
            case string s: w.Write(s); break;
            case bool b: w.Write(b); break;
            case int i: w.Write(i); break;
            case long l: w.Write(l); break;
            case short or byte or sbyte or ushort: w.Write(Convert.ToInt32(value, System.Globalization.CultureInfo.InvariantCulture)); break;
            case uint u: w.Write(u); break;
            case ulong ul: w.Write(ul); break;
            case double d: WriteNumber(ref w, d); break;
            case float f: WriteNumber(ref w, f); break;
            case decimal m: WriteNumber(ref w, (double)m); break;
            case Enum e: w.Write(Convert.ToInt64(e, System.Globalization.CultureInfo.InvariantCulture)); break;
            case JsonElement el: WriteElement(ref w, el, depth); break;
            case int[] ints:
                w.WriteArrayHeader(ints.Length);
                foreach (var x in ints) w.Write(x);
                break;
            case IDictionary<string, object?> map:
                w.WriteMapHeader(map.Count);
                foreach (var (k, v) in map)
                {
                    w.Write(k);
                    Write(ref w, v, depth + 1);
                }
                break;
            case IList list:
                w.WriteArrayHeader(list.Count);
                foreach (var item in list) Write(ref w, item, depth + 1);
                break;
            default:
                WriteElement(ref w, JsonSerializer.SerializeToElement(value, value.GetType(), Json), depth);
                break;
        }
    }

    /// <summary>Целое число пишется целым (компактнее), дробное — float64.</summary>
    private static void WriteNumber(ref MessagePackWriter w, double d)
    {
        if (Math.Abs(d) < 9e15 && d == Math.Floor(d)) w.Write((long)d);
        else w.Write(d);
    }

    private static void WriteElement(ref MessagePackWriter w, JsonElement el, int depth)
    {
        if (depth > MaxDepth) throw new InvalidOperationException("Слишком глубокая вложенность сообщения");
        switch (el.ValueKind)
        {
            case JsonValueKind.Object:
                var count = 0;
                foreach (var _ in el.EnumerateObject()) count++;
                w.WriteMapHeader(count);
                foreach (var p in el.EnumerateObject())
                {
                    w.Write(p.Name);
                    WriteElement(ref w, p.Value, depth + 1);
                }
                break;
            case JsonValueKind.Array:
                w.WriteArrayHeader(el.GetArrayLength());
                foreach (var item in el.EnumerateArray()) WriteElement(ref w, item, depth + 1);
                break;
            case JsonValueKind.String: w.Write(el.GetString()); break;
            case JsonValueKind.Number:
                if (el.TryGetInt64(out var l)) w.Write(l);
                else WriteNumber(ref w, el.GetDouble());
                break;
            case JsonValueKind.True: w.Write(true); break;
            case JsonValueKind.False: w.Write(false); break;
            default: w.WriteNil(); break;
        }
    }
}
