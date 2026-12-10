using System.Diagnostics;
using System.Net.WebSockets;
using System.Text.Json;
using System.Threading.Channels;
using GameBox.Abstractions;
using GameBox.Server.Features.Gateway.Services;
using GameBox.Server.Shared.Errors;
using GameBox.Server.Shared.Observability;
using GameBox.Server.Shared.Options;
using GameBox.Server.Shared.Security;

namespace GameBox.Server.Features.Rooms.Runtime;

/// <summary>
/// Комната: места игроков, их соединения и цикл матча. Весь игровой код выполняется в одной задаче
/// (<see cref="RunAsync"/>): команды приходят через <see cref="Channel{T}"/>, поэтому модулю не нужна синхронизация.
/// В тике нет обращений к базе и сети: отправка — только постановка в очередь соединения.
/// </summary>
public sealed class Room : IRoomContext
{
    private const int CountdownMs = 3000;
    private const int MaxCatchUpTicks = 12;
    private static readonly TimeSpan LoopPeriod = TimeSpan.FromMilliseconds(4);
    private static readonly TimeSpan FinishedLinger = TimeSpan.FromSeconds(60);

    private readonly Channel<RoomCommand> _inbox = Channel.CreateUnbounded<RoomCommand>(new UnboundedChannelOptions { SingleReader = true });
    private readonly Lock _seatLock = new();
    private readonly SeatState[] _seats;
    private readonly IGameModule _module;
    private readonly IGameRoom _game;
    private readonly GameBoxOptions _options;
    private readonly ILogger _logger;
    private readonly TimeProvider _time;
    private readonly GameBoxMetrics? _metrics;
    private long _countdownEndsMs;
    private DateTimeOffset _statusChangedAt;

    public Room(string code, IGameModule module, GameModeInfo mode, PlayerIdentity owner, uint seed, GameBoxOptions options, ILogger logger, TimeProvider time, GameBoxMetrics? metrics = null)
    {
        Code = code;
        _module = module;
        Mode = mode;
        Owner = owner;
        _options = options;
        _logger = logger;
        _time = time;
        _metrics = metrics;
        CreatedAt = _statusChangedAt = time.GetUtcNow();
        _seats = new SeatState[mode.Seats];
        for (var i = 0; i < _seats.Length; i++) _seats[i] = new SeatState();
        _game = module.CreateRoom(new RoomOptions(code, mode.Id, seed), this);
    }

    public string Code { get; }
    public string RoomId => Code;
    public string GameId => _module.Info.Id;
    public GameModeInfo Mode { get; }
    public PlayerIdentity Owner { get; }
    public DateTimeOffset CreatedAt { get; }
    public RoomStatus Status { get; private set; } = RoomStatus.Waiting;
    public MatchResult? Result { get; private set; }

    /// <summary>Событие окончания матча (запись истории и рейтинга — вне тика).</summary>
    public event Action<Room, MatchResult>? Finished;

    /* ---------- вызовы из HTTP и шлюза (любые потоки) ---------- */

    /// <summary>Занять место для игрока. Повторный вызов тем же игроком возвращает его место.</summary>
    public SeatReservation Reserve(PlayerIdentity player)
    {
        lock (_seatLock)
        {
            if (Status is RoomStatus.Finished or RoomStatus.Closed) return SeatReservation.Closed;
            for (var i = 0; i < _seats.Length; i++)
            {
                if (_seats[i].Player?.PlayerId == player.PlayerId) return SeatReservation.Ok(i);
            }
            for (var i = 0; i < _seats.Length; i++)
            {
                if (_seats[i].Player is null)
                {
                    _seats[i].Player = new PlayerSeat(i, player.PlayerId, player.Nick, player.IsGuest);
                    _seats[i].ReservedAt = _time.GetUtcNow();
                    return SeatReservation.Ok(i);
                }
            }
            return SeatReservation.Full;
        }
    }

    /// <summary>Игроки на местах (для записи матча).</summary>
    public IReadOnlyList<PlayerSeat> SeatedPlayers()
    {
        lock (_seatLock)
        {
            return _seats.Select(s => s.Player).OfType<PlayerSeat>().ToArray();
        }
    }

    public bool IsSeatOf(int seat, string playerId)
    {
        lock (_seatLock)
        {
            return seat >= 0 && seat < _seats.Length && _seats[seat].Player?.PlayerId == playerId;
        }
    }

    public bool Post(RoomCommand command) => _inbox.Writer.TryWrite(command);

    /* ---------- IRoomContext (только из цикла комнаты) ---------- */

    public void Broadcast(string type, object payload) => SendAll(Protocol.Encode(type, payload));

    public void Send(int seat, string type, object payload)
    {
        if (seat >= 0 && seat < _seats.Length) _seats[seat].Connection?.Send(Protocol.Encode(type, payload));
    }

    public void Log(string message, params object?[] args)
    {
#pragma warning disable CA2254 // шаблон приходит из модуля
        _logger.LogInformation($"[{Code}] {message}", args);
#pragma warning restore CA2254
    }

    /* ---------- цикл комнаты ---------- */

    public async Task RunAsync(CancellationToken stopping)
    {
        using var timer = new PeriodicTimer(LoopPeriod, _time);
        var clock = Stopwatch.StartNew();
        long simTicks = 0;
        long lastHousekeeping = 0;
        var tickRate = _module.Info.TickRate;
        var snapshotEvery = Math.Max(1, _module.Info.SnapshotEvery);
        using var scope = _logger.BeginScope(new Dictionary<string, object> { ["Room"] = Code, ["Game"] = GameId });
        try
        {
            while (Status != RoomStatus.Closed && await timer.WaitForNextTickAsync(stopping))
            {
                while (_inbox.Reader.TryRead(out var command)) Handle(command);

                if (Status == RoomStatus.Countdown && _countdownEndsMs >= 0 && clock.ElapsedMilliseconds >= _countdownEndsMs)
                {
                    _game.Start();
                    SetStatus(RoomStatus.Running);
                    Broadcast("start", new { tickRate, snapshotEvery });
                    clock.Restart();
                    simTicks = 0;
                }

                if (Status == RoomStatus.Running)
                {
                    var stepStarted = Stopwatch.GetTimestamp();
                    var due = clock.ElapsedTicks * tickRate / Stopwatch.Frequency;
                    var steps = 0;
                    while (simTicks < due && steps < MaxCatchUpTicks && Status == RoomStatus.Running)
                    {
                        _game.Tick();
                        simTicks++;
                        steps++;
                        if (simTicks % snapshotEvery == 0) Broadcast("snap", _game.GetSnapshot());
                        if (_game.GetResult() is { } result) Finish(result);
                    }
                    if (simTicks < due) simTicks = due; // сервер не успевает: пропускаем, а не копим отставание
                    if (steps > 0) _metrics?.TickDuration(GameId, Stopwatch.GetElapsedTime(stepStarted).TotalMilliseconds / steps);
                }

                if (clock.ElapsedMilliseconds - lastHousekeeping >= 1000 || Status != RoomStatus.Running)
                {
                    if (Housekeeping(clock.ElapsedMilliseconds)) lastHousekeeping = clock.ElapsedMilliseconds;
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception e)
        {
            _logger.LogError(e, "[{Code}] Цикл комнаты упал", Code);
            Broadcast("err", new { code = "room_crashed" });
        }
        finally
        {
            Close("server_stopping");
        }
    }

    private void Handle(RoomCommand command)
    {
        switch (command)
        {
            case RoomCommand.Attach a: Attach(a.Seat, a.Connection); break;
            case RoomCommand.Detach d: Detach(d.Connection); break;
            case RoomCommand.Ready r: SetReady(r.Seat, r.Connection, r.Value); break;
            case RoomCommand.Input i:
                if (Status == RoomStatus.Running && IsCurrent(i.Seat, i.Connection) && _seats[i.Seat].Player is { } p) _game.OnInput(p, i.Payload);
                break;
            case RoomCommand.Leave l: LeaveSeat(l.Seat, l.Connection, "left"); break;
        }
    }

    private bool IsCurrent(int seat, ClientConnection connection) =>
        seat >= 0 && seat < _seats.Length && ReferenceEquals(_seats[seat].Connection, connection);

    private void Attach(int seat, ClientConnection connection)
    {
        PlayerSeat? player;
        ClientConnection? old;
        lock (_seatLock)
        {
            player = _seats[seat].Player;
            if (player is null || Status is RoomStatus.Finished or RoomStatus.Closed)
            {
                connection.Send(Protocol.Encode("err", new { code = ErrorCodes.RoomClosed }));
                _ = connection.CloseAsync(WebSocketCloseStatus.NormalClosure, ErrorCodes.RoomClosed);
                return;
            }
            old = _seats[seat].Connection;
            _seats[seat].Connection = connection;
            _seats[seat].DisconnectedAt = null;
        }
        if (old is not null && !ReferenceEquals(old, connection))
        {
            old.Send(Protocol.Encode("bye", new { code = ErrorCodes.Replaced }));
            _ = old.CloseAsync(WebSocketCloseStatus.PolicyViolation, ErrorCodes.Replaced);
        }
        var reconnect = _seats[seat].Joined;
        _seats[seat].Joined = true;
        connection.Send(Protocol.Encode("welcome", new
        {
            room = Code,
            protocol = Protocol.Version,
            seat,
            game = GameId,
            mode = Mode.Id,
            version = _module.Info.Version,
            status = Status.ToString().ToLowerInvariant(),
            reconnect,
            graceSeconds = _options.ReconnectGraceSeconds,
        }));
        _game.OnJoin(player);
        _game.RequestFullSnapshot(); // новый или вернувшийся игрок получает полное состояние (препятствия) в ближайшем снапшоте
        UpdateLobbyStatus();
        BroadcastLobby();
        if (Status == RoomStatus.Running) Send(seat, "start", new { tickRate = _module.Info.TickRate, snapshotEvery = _module.Info.SnapshotEvery, resumed = true });
        _logger.LogInformation("[{Code}] Место {Seat}: {Nick} {What}", Code, seat, player.Nick, reconnect ? "вернулся" : "подключился");
    }

    private void Detach(ClientConnection connection)
    {
        for (var i = 0; i < _seats.Length; i++)
        {
            if (!ReferenceEquals(_seats[i].Connection, connection)) continue;
            lock (_seatLock)
            {
                _seats[i].Connection = null;
                _seats[i].DisconnectedAt = _time.GetUtcNow();
                if (Status is RoomStatus.Lobby or RoomStatus.Countdown or RoomStatus.Waiting) _seats[i].Ready = false;
            }
            if (Status == RoomStatus.Countdown) SetStatus(RoomStatus.Lobby);
            BroadcastLobby();
            _logger.LogInformation("[{Code}] Место {Seat}: соединение потеряно, ждём {Grace} с", Code, i, _options.ReconnectGraceSeconds);
        }
    }

    private void SetReady(int seat, ClientConnection connection, bool value)
    {
        if (!IsCurrent(seat, connection) || Status is not (RoomStatus.Lobby or RoomStatus.Waiting or RoomStatus.Countdown)) return;
        _seats[seat].Ready = value;
        if (!value && Status == RoomStatus.Countdown) SetStatus(RoomStatus.Lobby);
        UpdateLobbyStatus();
        BroadcastLobby();
    }

    private void LeaveSeat(int seat, ClientConnection? connection, string reason)
    {
        if (seat < 0 || seat >= _seats.Length) return;
        if (connection is not null && !IsCurrent(seat, connection)) return;
        PlayerSeat? player;
        ClientConnection? conn;
        bool beforeMatch, empty;
        lock (_seatLock)
        {
            player = _seats[seat].Player;
            conn = _seats[seat].Connection;
            if (player is null) return;
            beforeMatch = Status is not (RoomStatus.Running or RoomStatus.Finished);
            if (!beforeMatch)
            {
                // место в матче не освобождается: игрок считается ушедшим, матч решает модуль
                _seats[seat].Connection = null;
                _seats[seat].Gone = true;
            }
            else
            {
                _seats[seat] = new SeatState();
            }
            empty = _seats.All(s => s.Player is null);
        }
        if (Status == RoomStatus.Countdown) SetStatus(RoomStatus.Lobby);
        _game.OnLeave(player);
        if (conn is not null) _ = conn.CloseAsync(WebSocketCloseStatus.NormalClosure, reason);
        _logger.LogInformation("[{Code}] Место {Seat}: {Nick} ушёл ({Reason})", Code, seat, player.Nick, reason);
        // до начала матча комната живёт, пока в ней создатель: без него приглашение уже никуда не ведёт
        if (beforeMatch && (player.PlayerId == Owner.PlayerId || empty))
        {
            Close(player.PlayerId == Owner.PlayerId ? ErrorCodes.OwnerLeft : "empty");
            return;
        }
        UpdateLobbyStatus();
        BroadcastLobby();
    }

    private void UpdateLobbyStatus()
    {
        if (Status is RoomStatus.Running or RoomStatus.Finished or RoomStatus.Closed) return;
        bool full, allReady;
        lock (_seatLock)
        {
            full = _seats.All(s => s.Player is not null);
            allReady = full && _seats.All(s => s.Ready && s.Connection is not null);
        }
        if (allReady && Status != RoomStatus.Countdown)
        {
            SetStatus(RoomStatus.Countdown);
            _countdownEndsMs = -1; // выставляется в Housekeeping относительно часов цикла
            Broadcast("countdown", new { ms = CountdownMs });
        }
        else if (!allReady)
        {
            SetStatus(full ? RoomStatus.Lobby : RoomStatus.Waiting);
        }
    }

    private void BroadcastLobby()
    {
        object[] players;
        lock (_seatLock)
        {
            players = _seats.Select((s, i) => (object)new
            {
                seat = i,
                nick = s.Player?.Nick,
                guest = s.Player?.IsGuest,
                ready = s.Ready,
                connected = s.Connection is not null,
            }).ToArray();
        }
        Broadcast("lobby", new { status = Status.ToString().ToLowerInvariant(), players });
    }

    /// <summary>Таймауты: heartbeat, grace-период, время жизни комнаты. true — проверка выполнена.</summary>
    private bool Housekeeping(long loopMs)
    {
        if (Status == RoomStatus.Countdown && _countdownEndsMs < 0) _countdownEndsMs = loopMs + CountdownMs;
        var now = _time.GetUtcNow();

        for (var i = 0; i < _seats.Length; i++)
        {
            var conn = _seats[i].Connection;
            if (conn is not null && conn.SilentMs > _options.HeartbeatTimeoutSeconds * 1000L)
            {
                _logger.LogInformation("[{Code}] Место {Seat}: нет heartbeat, отключаем", Code, i);
                conn.Abort();
                Detach(conn);
            }
            if (_seats[i].Player is not null && !_seats[i].Gone && _seats[i].Connection is null)
            {
                var since = _seats[i].DisconnectedAt ?? _seats[i].ReservedAt;
                if (now - since > TimeSpan.FromSeconds(_options.ReconnectGraceSeconds)) LeaveSeat(i, null, "grace_expired");
            }
        }

        var age = now - _statusChangedAt;
        if (Status is RoomStatus.Waiting or RoomStatus.Lobby && now - CreatedAt > TimeSpan.FromSeconds(_options.RoomTtlSeconds))
        {
            Close("expired");
        }
        else if (Status == RoomStatus.Finished && age > FinishedLinger)
        {
            Close("finished");
        }
        return true;
    }

    private void Finish(MatchResult result)
    {
        if (Status is RoomStatus.Finished or RoomStatus.Closed) return;
        Result = result;
        SetStatus(RoomStatus.Finished);
        Broadcast("snap", _game.GetSnapshot());
        Broadcast("end", new { winnerSeat = result.WinnerSeat, scores = result.Scores, ticks = result.Ticks });
        _logger.LogInformation("[{Code}] Матч окончен: победитель {Winner}, счёт {Scores}", Code, result.WinnerSeat, string.Join(":", result.Scores));
        try { Finished?.Invoke(this, result); }
        catch (Exception e) { _logger.LogError(e, "[{Code}] Ошибка обработчика окончания матча", Code); }
    }

    public void Close(string reason)
    {
        if (Status == RoomStatus.Closed) return;
        SetStatus(RoomStatus.Closed);
        _inbox.Writer.TryComplete();
        var bye = Protocol.Encode("bye", new { code = reason });
        foreach (var s in _seats)
        {
            if (s.Connection is null) continue;
            s.Connection.Send(bye);
            _ = s.Connection.CloseAsync(WebSocketCloseStatus.NormalClosure, reason);
        }
        _logger.LogInformation("[{Code}] Комната закрыта ({Reason})", Code, reason);
    }

    private void SendAll(byte[] message)
    {
        foreach (var s in _seats) s.Connection?.Send(message);
    }

    private void SetStatus(RoomStatus status)
    {
        if (Status == status) return;
        Status = status;
        _statusChangedAt = _time.GetUtcNow();
    }

    private sealed class SeatState
    {
        public PlayerSeat? Player { get; set; }
        public ClientConnection? Connection { get; set; }
        public bool Ready { get; set; }
        public bool Joined { get; set; }
        public bool Gone { get; set; }
        public DateTimeOffset ReservedAt { get; set; }
        public DateTimeOffset? DisconnectedAt { get; set; }
    }
}
