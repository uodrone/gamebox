using System.Text.Json;
using GameBox.Abstractions;
using GameBox.Games.SnowCraft.Simulation;

namespace GameBox.Games.SnowCraft.Module;

/// <summary>
/// Дуэль 3 на 3 по сети. Сервер авторитетный: считает симуляцию, принимает только ввод.
/// Место 0 играет за сторону P (справа снизу), место 1 — за сторону E (слева сверху).
/// </summary>
public sealed class SnowCraftDuelRoom(RoomOptions options, IRoomContext context, string version) : IGameRoom
{
    /// <summary>Пауза между раундами (баннер на клиенте), тиков.</summary>
    public const int RoundPauseTicks = 110;

    /// <summary>Предел координат во вводе: всё дальше — заведомо мусор.</summary>
    private const int CoordLimit = 4000;

    private const int MaxEventsPerSnapshot = 96;

    private readonly SnowCraftSim _sim = new(options.Seed, SimMode.Duel);
    private readonly List<SimEvent> _events = [];
    private bool _started;
    private int _pause;
    private int? _forfeitWinner;
    private MatchResult? _result;
    private List<Obstacle>? _sentObstacles;

    public static Side SideOf(int seat) => seat == 0 ? Side.P : Side.E;

    public void OnJoin(PlayerSeat player) =>
        context.Send(player.Seat, "hello", new { side = SideOf(player.Seat) == Side.P ? "p" : "e", mode = "duel", seed = options.Seed });

    public void OnLeave(PlayerSeat player)
    {
        if (_result is not null || !_started) return;
        _forfeitWinner = player.Seat == 0 ? 1 : 0;
        context.Log("Игрок {Seat} покинул матч, победа присуждается месту {Winner}", player.Seat, _forfeitWinner);
        Finish(_forfeitWinner);
    }

    /// <summary>Ввод: [тип 0..3, индекс мальчика 0..2, x, y]. Неверный ввод молча отбрасывается.</summary>
    public void OnInput(PlayerSeat player, JsonElement input)
    {
        if (!_started || _result is not null || _sim.Phase != SimPhase.Playing) return;
        if (input.ValueKind != JsonValueKind.Array || input.GetArrayLength() != 4) return;
        Span<int> v = stackalloc int[4];
        var i = 0;
        foreach (var item in input.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Number || !item.TryGetInt32(out v[i])) return;
            i++;
        }
        if (v[0] is < 0 or > 3 || v[1] is < 0 or >= SnowCraftConfig.DuelBoys) return;
        if (Math.Abs(v[2]) > CoordLimit || Math.Abs(v[3]) > CoordLimit) return;
        _sim.QueueInput(new InputCommand(SideOf(player.Seat), (CommandType)v[0], v[1], v[2], v[3]));
    }

    public void Start()
    {
        if (_started) return;
        _started = true;
        _sim.StartRound(1);
        _events.AddRange(_sim.ConsumeEvents());
    }

    public void Tick()
    {
        if (!_started || _result is not null) return;
        switch (_sim.Phase)
        {
            case SimPhase.Playing:
                _sim.Step();
                Collect();
                if (_sim.Phase == SimPhase.RoundWon) _pause = RoundPauseTicks;
                else if (_sim.Phase == SimPhase.MatchOver) Finish(_sim.Winner is { } w ? (w == Side.P ? 0 : 1) : null);
                break;
            case SimPhase.RoundWon:
                if (--_pause <= 0)
                {
                    _sim.AdvanceRound();
                    Collect();
                }
                break;
        }
    }

    /// <summary>Следующий снапшот повторит препятствия (игрок подключился или вернулся).</summary>
    public void RequestFullSnapshot() => _sentObstacles = null;

    /// <summary>
    /// Снапшот — позиционный массив (формат описан в docs/PROTOCOL.md):
    /// [tick, phase, round, roundTicks, winsP, winsE, winner, player[], enemies[], balls[], obstacles | null, events[]].
    /// Препятствия меняются только в начале раунда, поэтому отправляются лишь в ключевых снапшотах.
    /// </summary>
    public object GetSnapshot()
    {
        var events = _events.Count == 0 ? [] : _events.Select(e => new object[] { e.Type, SideCode(e.Side), e.X, e.Y, e.Value }).ToArray();
        _events.Clear();
        int[][]? obstacles = null;
        if (!ReferenceEquals(_sentObstacles, _sim.Obstacles))
        {
            _sentObstacles = _sim.Obstacles;
            obstacles = _sim.Obstacles.Select(o => new[] { (int)o.Kind, o.X, o.Y, o.Rx, o.Ry }).ToArray();
        }
        return new object?[]
        {
            _sim.Tick,
            (int)_sim.Phase,
            _sim.Round,
            _sim.RoundTicks,
            _sim.WinsP,
            _sim.WinsE,
            SideCode(_sim.Winner),
            _sim.Player.Select(BoyRow).ToArray(),
            _sim.Enemies.Select(BoyRow).ToArray(),
            _sim.Balls.Select(b => new[] { b.Id, (int)b.Owner, b.X, b.Y }).ToArray(),
            obstacles,
            events,
        };
    }

    public MatchResult? GetResult() => _result;

    private void Collect()
    {
        foreach (var e in _sim.ConsumeEvents())
        {
            if (_events.Count < MaxEventsPerSnapshot) _events.Add(e);
        }
    }

    private void Finish(int? winnerSeat)
    {
        _result ??= new MatchResult(winnerSeat, [_sim.WinsP, _sim.WinsE], _sim.Tick, version);
    }

    private static int[] BoyRow(Boy b) => [b.X, b.Y, (int)b.State, b.Hits, b.Power];

    private static int SideCode(Side? side) => side switch { Side.P => 0, Side.E => 1, _ => -1 };
}
