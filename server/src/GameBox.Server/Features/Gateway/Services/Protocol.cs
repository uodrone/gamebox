using System.Text.Json;

namespace GameBox.Server.Features.Gateway.Services;

/// <summary>
/// Платформенная обёртка сообщений (ТЗ 9): { t: тип, v: версия протокола, room: код комнаты, d: полезная нагрузка игры }.
/// Платформенные типы: welcome, lobby, countdown, start, snap, end, pong, err, bye. Игровые — на усмотрение модуля.
/// Клиент → сервер: ping, ready, in (ввод), leave.
/// </summary>
public static class Protocol
{
    public const int Version = 1;

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static byte[] Encode(string type, string room, object? payload) =>
        JsonSerializer.SerializeToUtf8Bytes(new Envelope(type, Version, room, payload), Json);

    private sealed record Envelope(string T, int V, string Room, object? D);
}
