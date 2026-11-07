using System.Collections.Concurrent;
using System.Security.Cryptography;
using GameBox.Abstractions;
using GameBox.Server.Auth;
using Microsoft.Extensions.Options;

namespace GameBox.Server.Rooms;

/// <summary>Активные комнаты по коду. Код — случайный, достаточной длины (ТЗ 12), без похожих символов.</summary>
public sealed class RoomRegistry(
    IOptions<GameBoxOptions> options,
    ILoggerFactory loggers,
    TimeProvider time,
    IHostApplicationLifetime lifetime)
{
    public const int CodeLength = 10;
    private const string Alphabet = "abcdefghjkmnpqrstuvwxyz23456789";

    private readonly ConcurrentDictionary<string, Room> _rooms = new(StringComparer.Ordinal);

    public int Count => _rooms.Count;

    public static string NewCode() => RandomNumberGenerator.GetString(Alphabet, CodeLength);

    public static bool LooksLikeCode(string? code) =>
        code is { Length: CodeLength } && code.All(c => Alphabet.Contains(c, StringComparison.Ordinal));

    public int ActiveRoomsOf(string playerId) =>
        _rooms.Values.Count(r => r.Owner.PlayerId == playerId && r.Status is RoomStatus.Waiting or RoomStatus.Lobby or RoomStatus.Countdown or RoomStatus.Running);

    public Room Create(IGameModule module, GameModeInfo mode, PlayerIdentity owner)
    {
        var seed = BitConverter.ToUInt32(RandomNumberGenerator.GetBytes(4));
        while (true)
        {
            var code = NewCode();
            var room = new Room(code, module, mode, owner, seed, options.Value, loggers.CreateLogger<Room>(), time);
            if (!_rooms.TryAdd(code, room)) continue;
            _ = Task.Run(async () =>
            {
                await room.RunAsync(lifetime.ApplicationStopping);
                _rooms.TryRemove(code, out _);
            });
            return room;
        }
    }

    public Room? Find(string? code) =>
        code is not null && _rooms.TryGetValue(code, out var room) && room.Status != RoomStatus.Closed ? room : null;

    public IReadOnlyCollection<Room> Snapshot() => _rooms.Values.ToArray();
}
