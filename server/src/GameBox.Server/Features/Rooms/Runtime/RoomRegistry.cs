using System.Collections.Concurrent;
using System.Security.Cryptography;
using GameBox.Abstractions;
using GameBox.Server.Features.Matches.Dtos;
using GameBox.Server.Features.Matches.Services;
using GameBox.Server.Shared.Observability;
using GameBox.Server.Shared.Options;
using GameBox.Server.Shared.Security;
using Microsoft.Extensions.Options;

namespace GameBox.Server.Features.Rooms.Runtime;

/// <summary>Активные комнаты по коду. Код — случайный, достаточной длины (ТЗ 12), без похожих символов.</summary>
public sealed class RoomRegistry(
    IOptions<GameBoxOptions> options,
    ILoggerFactory loggers,
    TimeProvider time,
    IHostApplicationLifetime lifetime,
    MatchRecorder recorder,
    GameBoxMetrics metrics)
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
            var room = new Room(code, module, mode, owner, seed, options.Value, loggers.CreateLogger<Room>(), time, metrics);
            if (!_rooms.TryAdd(code, room)) continue;
            metrics.TrackRooms(Snapshot);
            room.Finished += (r, _) => metrics.MatchFinished(r.GameId, r.Mode.Id);
            room.Finished += (r, result) => recorder.Enqueue(new MatchRecordDto(
                Guid.CreateVersion7(),
                r.GameId,
                r.Mode.Id,
                r.Code,
                result.WinnerSeat,
                result.Scores,
                result.Ticks,
                result.GameVersion,
                r.SeatedPlayers().Select(p => new MatchPlayerDto(p.Seat, p.PlayerId, p.Nick, p.IsGuest)).ToArray(),
                time.GetUtcNow()));
            // цикл комнаты живёт дольше запроса, который её создал: контекст запроса (correlation-id, trace) не наследуется
            using (ExecutionContext.SuppressFlow())
            {
                _ = Task.Run(async () =>
                {
                    await room.RunAsync(lifetime.ApplicationStopping);
                    _rooms.TryRemove(code, out _);
                });
            }
            return room;
        }
    }

    public Room? Find(string? code) =>
        code is not null && _rooms.TryGetValue(code, out var room) && room.Status != RoomStatus.Closed ? room : null;

    public IReadOnlyCollection<Room> Snapshot() => _rooms.Values.ToArray();
}
