using GameBox.Server.Auth;
using GameBox.Server.Games;
using GameBox.Server.Rooms;

namespace GameBox.Server.Matchmaking;

/// <summary>Итог ожидания в очереди: билет в комнату или таймаут (тогда клиент предлагает бота).</summary>
public sealed record QuickMatchResult(string? RoomCode, string? Ticket, int Seat, bool TimedOut, bool Cancelled);

/// <summary>
/// Очередь быстрых случайных сессий (FR-3): первый пришедший ждёт, второй создаёт комнату и раздаёт обоим билеты.
/// Рейтинг в первой версии не учитывается. Очередь живёт в памяти процесса.
/// </summary>
public sealed class QuickMatchQueue(GameCatalog catalog, RoomRegistry rooms, TicketService tickets, ILogger<QuickMatchQueue> logger)
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, Waiter> _waiting = new(StringComparer.Ordinal);

    public async Task<QuickMatchResult> EnqueueAsync(PlayerIdentity player, string gameId, string mode, TimeSpan wait, CancellationToken ct)
    {
        var found = catalog.FindMode(gameId, mode) ?? throw new ArgumentException("Неизвестная игра или режим");
        var key = $"{gameId}/{mode}";
        Waiter me;
        lock (_lock)
        {
            if (_waiting.TryGetValue(key, out var other) && other.Player.PlayerId != player.PlayerId && !other.Done.Task.IsCompleted)
            {
                _waiting.Remove(key);
                var room = rooms.Create(found.Module, found.Mode, other.Player);
                var a = room.Reserve(other.Player);
                var b = room.Reserve(player);
                other.Done.TrySetResult(new QuickMatchResult(room.Code, tickets.Issue(room.Code, a.Seat, other.Player), a.Seat, false, false));
                logger.LogInformation("Быстрая игра {Key}: {A} и {B} в комнате {Code}", key, other.Player.Nick, player.Nick, room.Code);
                return new QuickMatchResult(room.Code, tickets.Issue(room.Code, b.Seat, player), b.Seat, false, false);
            }
            other?.Done.TrySetResult(new QuickMatchResult(null, null, -1, false, Cancelled: true)); // тот же игрок встал повторно
            me = new Waiter(player);
            _waiting[key] = me;
        }

        try
        {
            return await me.Done.Task.WaitAsync(wait, ct);
        }
        catch (Exception e) when (e is TimeoutException or OperationCanceledException)
        {
            lock (_lock)
            {
                if (_waiting.TryGetValue(key, out var w) && ReferenceEquals(w, me)) _waiting.Remove(key);
            }
            // соперник мог найтись в последний момент
            if (me.Done.Task.IsCompletedSuccessfully) return me.Done.Task.Result;
            me.Done.TrySetCanceled();
            return new QuickMatchResult(null, null, -1, TimedOut: e is TimeoutException, Cancelled: e is OperationCanceledException);
        }
    }

    /// <summary>Выйти из очереди в любой момент.</summary>
    public bool Cancel(PlayerIdentity player)
    {
        lock (_lock)
        {
            foreach (var (key, w) in _waiting)
            {
                if (w.Player.PlayerId != player.PlayerId) continue;
                _waiting.Remove(key);
                w.Done.TrySetResult(new QuickMatchResult(null, null, -1, false, Cancelled: true));
                return true;
            }
        }
        return false;
    }

    private sealed class Waiter(PlayerIdentity player)
    {
        public PlayerIdentity Player { get; } = player;
        public TaskCompletionSource<QuickMatchResult> Done { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
