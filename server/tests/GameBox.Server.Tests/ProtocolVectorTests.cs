using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using GameBox.Games.SnowCraft.Module;
using GameBox.Server.Features.Gateway.Services;
using MessagePack;

namespace GameBox.Server.Tests;

/// <summary>
/// Общие векторы протокола v2 (shared/test-vectors/protocol/messages.json): сервер кодирует каждое сообщение
/// байт в байт как записано, а клиентские сообщения сервер разбирает. Те же векторы проверяет клиент на JS.
/// </summary>
public sealed class ProtocolVectorTests
{
    private static string FindPath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "shared", "test-vectors", "protocol", "messages.json");
            if (File.Exists(candidate)) return candidate;
            dir = dir.Parent;
        }
        throw new FileNotFoundException("Не найден shared/test-vectors/protocol/messages.json");
    }

    [Fact]
    public void Сервер_кодирует_сообщения_как_в_векторах()
    {
        var path = FindPath();
        var root = JsonNode.Parse(File.ReadAllText(path))!;
        var rewrite = Environment.GetEnvironmentVariable("GAMEBOX_WRITE_PROTOCOL_VECTORS") == "1";
        foreach (var message in root["messages"]!.AsArray())
        {
            using var value = JsonDocument.Parse(message!["value"]!.ToJsonString());
            var hex = Convert.ToHexStringLower(WireEncoder.Encode(value.RootElement));
            if (rewrite) message["hex"] = hex;
            else Assert.Equal((string?)message["hex"], hex);
        }
        if (rewrite)
        {
            File.WriteAllText(path, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }) + "\n");
        }
    }

    [Fact]
    public void Сервер_разбирает_сообщения_клиента()
    {
        var root = JsonNode.Parse(File.ReadAllText(FindPath()))!;
        foreach (var message in root["messages"]!.AsArray().Where(m => (bool?)m!["client"] == true))
        {
            var bytes = Convert.FromHexString((string)message!["hex"]!);
            Assert.True(Protocol.TryDecode(bytes, out var type, out var payload), (string?)message["name"]);
            var expected = message["value"]!.AsArray();
            Assert.Equal((string?)expected[0], type);
            if (expected.Count > 1) Assert.True(JsonNode.DeepEquals(expected[1], JsonNode.Parse(payload.GetRawText())), (string?)message["name"]);
            else Assert.Equal(JsonValueKind.Undefined, payload.ValueKind);
        }
    }

    [Fact]
    public void Мусор_и_лишняя_вложенность_отклоняются()
    {
        Assert.False(Protocol.TryDecode(new byte[] { 0xc1 }, out _, out _)); // зарезервированный байт
        Assert.False(Protocol.TryDecode(new byte[] { 0x92, 0x01, 0x02 }, out _, out _)); // тип не строка
        Assert.False(Protocol.TryDecode(new byte[] { 0x91 }, out _, out _)); // обрыв
        var deep = Protocol.Encode("in", new object[] { new object[] { new object[] { new object[] { new object[] { new object[] { new object[] { new object[] { 1 } } } } } } } });
        Assert.False(Protocol.TryDecode(deep, out _, out _));
    }

    [Fact]
    public void Снапшот_модуля_кодируется_так_же_как_его_JSON_модель()
    {
        // прямой путь (массивы int) и путь через JsonElement дают одинаковые байты — векторы покрывают оба
        var room = new SnowCraftModule().CreateRoom(new Abstractions.RoomOptions("abcdefghjk", "duel", 5), new NullContext());
        room.Start();
        for (var i = 0; i < 30; i++) room.Tick();
        var snapshot = room.GetSnapshot();
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(snapshot));
        Assert.Equal(WireEncoder.Encode(json.RootElement), WireEncoder.Encode(snapshot));
    }

    [Fact]
    public void MessagePack_вдвое_компактнее_JSON_той_же_структуры()
    {
        var room = new SnowCraftModule().CreateRoom(new Abstractions.RoomOptions("abcdefghjk", "duel", 77), new NullContext());
        room.Start();
        long json = 0, binary = 0;
        for (var i = 1; i <= 600; i++)
        {
            room.Tick();
            if (i % 3 != 0) continue;
            var snapshot = room.GetSnapshot();
            json += JsonSerializer.SerializeToUtf8Bytes(new { t = "snap", v = 1, room = "abcdefghjk", d = snapshot }).Length;
            binary += Protocol.Encode("snap", snapshot).Length;
        }
        // против JSON той же позиционной структуры; против прежнего протокола v1 (объекты, препятствия в каждом снапшоте) — ~3,3 раза
        Assert.True(binary * 2 <= json, $"MessagePack {binary} Б против JSON {json} Б");
        Assert.Equal(0, MessagePackSerializer.Deserialize<object[]>(Protocol.Encode("snap", room.GetSnapshot())).Length - 2);
    }

    private sealed class NullContext : Abstractions.IRoomContext
    {
        public string RoomId => "abcdefghjk";

        public void Broadcast(string type, object payload)
        {
        }

        public void Send(int seat, string type, object payload)
        {
        }

        public void Log(string message, params object?[] args)
        {
        }
    }
}
