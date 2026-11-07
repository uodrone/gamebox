using System.Text.Json;
using MessagePack;

namespace GameBox.Server.Features.Gateway.Services;

/// <summary>
/// Протокол GameBox, версия 2 (ТЗ 9, 17.5): бинарные кадры WebSocket в MessagePack, сообщение — массив [тип, данные].
/// Версия протокола согласуется при подключении (/ws?ticket=…&amp;v=2), код комнаты и версия игры приходят один раз
/// в welcome — поэтому в каждом снапшоте их нет.
/// Сервер → клиент: welcome, lobby, countdown, start, snap, end, pong, err, bye и игровые типы модуля.
/// Клиент → сервер: ping, ready, in (ввод), leave.
/// </summary>
public static class Protocol
{
    public const int Version = 2;

    /// <summary>Входящие данные — недоверенные: ограничены глубина и размер коллекций.</summary>
    private static readonly MessagePackSerializerOptions Untrusted = MessagePackSerializerOptions.Standard
        .WithSecurity(MessagePackSecurity.UntrustedData.WithMaximumObjectGraphDepth(8));

    public static byte[] Encode(string type, object? payload) => WireEncoder.Encode(new object?[] { type, payload });

    /// <summary>Разбор сообщения клиента [тип, данные]. Данные отдаются модулю как JsonElement (контракт IGameRoom).</summary>
    public static bool TryDecode(ReadOnlyMemory<byte> message, out string type, out JsonElement payload)
    {
        type = "";
        payload = default;
        string json;
        try
        {
            json = MessagePackSerializer.ConvertToJson(message, Untrusted);
        }
        catch (Exception e) when (e is MessagePackSerializationException or EndOfStreamException or InsufficientExecutionStackException)
        {
            return false;
        }
        using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 8 });
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() is < 1 or > 2) return false;
        if (root[0].ValueKind != JsonValueKind.String) return false;
        type = root[0].GetString()!;
        if (root.GetArrayLength() == 2) payload = root[1].Clone();
        return true;
    }
}
