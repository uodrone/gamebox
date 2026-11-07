using C = GameBox.Games.SnowCraft.Simulation.SnowCraftConfig;

namespace GameBox.Games.SnowCraft.Simulation;

/// <summary>
/// Игровая логика SnowCraft — эталон на C#, побитово совпадает с sim.js (проверяется общими тестовыми векторами).
/// Не зависит от времени и системной случайности, все величины целые.
/// Режимы: Solo — игрок против компьютера; Duel — симметричная дуэль 3 на 3, серия до двух побед.
/// </summary>
public sealed class SnowCraftSim(uint seed, SimMode mode = SimMode.Solo)
{
    private List<InputCommand> _pending = [];

    public SimMode Mode { get; } = mode;
    public uint Seed { get; } = seed;
    public Rng Rng { get; } = new(seed);
    public int Tick { get; private set; }
    public int Round { get; private set; }
    public int RoundTicks { get; private set; }
    public int Score { get; private set; }
    public SimPhase Phase { get; private set; } = SimPhase.Idle;
    public int WinsP { get; private set; }
    public int WinsE { get; private set; }
    /// <summary>Победитель последнего раунда или матча в дуэли (null — ничья).</summary>
    public Side? Winner { get; private set; }
    public List<Boy> Player { get; private set; } = [];
    public List<Boy> Enemies { get; private set; } = [];
    public List<Ball> Balls { get; private set; } = [];
    public List<Obstacle> Obstacles { get; private set; } = [];
    public List<InputRecord> Log { get; } = [];
    public List<SimEvent> Events { get; private set; } = [];
    public int NextId { get; private set; } = 1;

    /* ---------- статические помощники ---------- */

    /// <summary>Граница сторон: сторона E слева-сверху (x &lt;= Diag(y)), сторона P справа-снизу.</summary>
    public static int Diag(int y) => 2 * (C.StageH - y);

    public static int EnemiesForRound(int round) => C.EnemyBase + round;

    private static int Clamp(int v, int a, int b) => v < a ? a : v > b ? b : v;

    /// <summary>Точка внутри эллипса препятствия (с запасом pad). Целочисленно, в long: без переполнения.</summary>
    private static bool InsideObstacle(Obstacle o, int x, int y, int padX = 0, int padY = 0)
    {
        long ax = o.Rx + padX;
        long ay = o.Ry + padY;
        long dx = x - o.X;
        long dy = y - o.Y;
        return dx * dx * ay * ay + dy * dy * ax * ax < ax * ax * ay * ay;
    }

    /// <summary>
    /// Повторный прогон партии по seed и логу ввода (серверная проверка результата).
    /// onTick вызывается после каждого шага с (тик, хеш состояния).
    /// </summary>
    public static ReplayResult Replay(ReplayRequest req, Action<int, uint>? onTick = null)
    {
        ArgumentNullException.ThrowIfNull(req);
        var g = new SnowCraftSim(req.Seed, req.Mode);
        g.StartRound(1);
        var log = req.Log;
        var i = 0;
        while (g.Tick < req.EndTick)
        {
            if (g.Phase == SimPhase.RoundWon) { g.AdvanceRound(); continue; }
            if (g.Phase != SimPhase.Playing) break;
            while (i < log.Count && log[i].Tick == g.Tick + 1) g._pending.Add(log[i++].ToCommand());
            g.Step();
            g.Events.Clear();
            onTick?.Invoke(g.Tick, g.StateHash());
        }
        return new ReplayResult(g.Score, g.Round, g.Phase, g.Tick, g.StateHash(), g.WinsP, g.WinsE);
    }

    /* ---------- события ---------- */

    public List<SimEvent> ConsumeEvents()
    {
        var ev = Events;
        Events = [];
        return ev;
    }

    private void Emit(string type, Side? side, int x, int y, int value) => Events.Add(new SimEvent(type, side, x, y, value));

    /* ---------- препятствия ---------- */

    /// <summary>Занята ли точка для тела мальчика.</summary>
    public bool BlockedForBody(int x, int y)
    {
        foreach (var o in Obstacles)
        {
            if (InsideObstacle(o, x, y, C.BodyPadX, C.BodyPadY)) return true;
        }
        return false;
    }

    private List<Obstacle> BuildObstacles()
    {
        var list = new List<Obstacle>();
        foreach (var f in C.Forts) list.Add(new Obstacle { Kind = ObstacleKind.Fort, X = f.X, Y = f.Y, Rx = C.FortRx, Ry = C.FortRy });
        foreach (var t in C.BigTrees) list.Add(new Obstacle { Kind = ObstacleKind.BigTree, X = t.X, Y = t.Y, Rx = C.BigTreeRx, Ry = C.BigTreeRy });
        // небольшие ёлки: по две на каждую сторону, подальше от границы, крепостей и стартовых позиций
        var starts = Mode == SimMode.Duel ? C.PlayerStart.Concat(C.DuelEStart).ToArray() : C.PlayerStart;
        for (var i = 0; i < C.TreesPerRound; i++)
        {
            var computerSide = i % 2 == 0;
            StagePoint? best = null;
            for (var attempt = 0; attempt < 80; attempt++)
            {
                var y = Rng.Int(140, C.StageH - 90);
                var x = Rng.Int(140, C.StageW - 140);
                var d = Diag(y);
                if (computerSide ? x > d - 110 : x < d + 110) continue;
                var ok = true;
                foreach (var o in list)
                {
                    if (Math.Abs(o.X - x) < 130 && Math.Abs(o.Y - y) < 70) { ok = false; break; }
                }
                foreach (var p in starts)
                {
                    if (Math.Abs(p.X - x) < 110 && Math.Abs(p.Y - y) < 90) { ok = false; break; }
                }
                if (ok) { best = new StagePoint(x, y); break; }
            }
            if (best is { } b) list.Add(new Obstacle { Kind = ObstacleKind.Tree, X = b.X, Y = b.Y, Rx = C.TreeRx, Ry = C.TreeRy });
        }
        return list;
    }

    /* ---------- раунд ---------- */

    private static Boy HumanBoy(int i, StagePoint p) => new() { Id = i, X = p.X, Y = p.Y, State = BoyState.Ready };

    public void StartRound(int round)
    {
        Round = round;
        RoundTicks = 0;
        Phase = SimPhase.Playing;
        Balls = [];
        _pending = [];
        Obstacles = BuildObstacles();
        Player = C.PlayerStart.Select((p, i) => HumanBoy(i, p)).ToList();
        if (Mode == SimMode.Duel)
        {
            Enemies = C.DuelEStart.Select((p, i) => HumanBoy(i, p)).ToList();
            Emit("roundStart", null, 0, 0, round);
            return;
        }
        var n = EnemiesForRound(round);
        var enemies = new List<Boy>(n);
        for (var i = 0; i < n; i++)
        {
            int x = 0, y = 0;
            for (var attempt = 0; attempt < 24; attempt++)
            {
                y = Rng.Int(C.SpawnYMin, C.SpawnYMax);
                x = Rng.Int(C.EdgeMargin, Math.Max(C.EdgeMargin, Diag(y) - 48));
                var free = !BlockedForBody(x, y);
                foreach (var o in enemies)
                {
                    if (free && Math.Abs(o.X - x) < 44 && Math.Abs(o.Y - y) < 30) free = false;
                }
                if (free) break;
            }
            enemies.Add(new Boy { Id = i, X = x, Y = y, State = BoyState.Ready, Wait = Rng.Int(0, 50) });
        }
        Enemies = enemies;
        Emit("roundStart", null, 0, 0, round);
    }

    public void AdvanceRound()
    {
        if (Phase == SimPhase.RoundWon) StartRound(Round + 1);
    }

    /// <summary>Изменение счёта: счёт не опускается ниже нуля после каждого события.</summary>
    public void ApplyScore(int delta, int x = 0, int y = 0)
    {
        Score = Math.Max(0, Score + delta);
        Emit("score", null, x, y, delta);
    }

    public int RemainingEnemies()
    {
        var n = 0;
        foreach (var e in Enemies) if (e.State != BoyState.Dead) n++;
        return n;
    }

    private int CountBalls(Side owner)
    {
        var n = 0;
        foreach (var b in Balls) if (b.Owner == owner) n++;
        return n;
    }

    private void SpawnBall(Side owner, Boy boy, int power)
    {
        var dir = owner == Side.P ? -1 : 1;
        Balls.Add(new Ball
        {
            Id = NextId++, Owner = owner,
            X = boy.X, Y = boy.Y - C.HandHeight,
            Dx = dir * C.SnowballSpeedX, Dy = dir * C.SnowballSpeedY,
            Power = power, Range = power * C.RangePerPower, Steps = 0,
        });
        Emit("throw", owner, boy.X, boy.Y, power);
    }

    /// <summary>Перемещение управляемого мальчика: в границах своей стороны и не в препятствие.</summary>
    private bool MoveBoy(Side side, Boy boy, int x, int y)
    {
        if (side == Side.P)
        {
            y = Clamp(y, C.PlayerYMin, C.PlayerYMax);
            x = Clamp(x, Diag(y) + 16, C.StageW - 20);
        }
        else
        {
            y = Clamp(y, C.PlayerYMin, C.DuelEYMax);
            x = Clamp(x, C.DuelEXMin, Diag(y) - 16);
        }
        if (BlockedForBody(x, y)) return false;
        boy.X = x;
        boy.Y = y;
        return true;
    }

    /// <summary>Сторона, которой управляет человек: в соло только P, в дуэли обе.</summary>
    public bool IsHumanSide(Side side) => side == Side.P || (side == Side.E && Mode == SimMode.Duel);

    public List<Boy> BoysOf(Side side) => side == Side.P ? Player : Enemies;

    /// <summary>Индекс готового мальчика стороны под точкой (x, y), либо -1.</summary>
    public int PickBoy(int x, int y, Side side)
    {
        int best = -1, bestD = int.MaxValue;
        var boys = BoysOf(side);
        for (var i = 0; i < boys.Count; i++)
        {
            var b = boys[i];
            if (b.State != BoyState.Ready) continue;
            if (Math.Abs(x - b.X) > 24 || y < b.Y - 56 || y > b.Y + 10) continue;
            var d = Math.Abs(x - b.X) + Math.Abs(y - (b.Y - 22));
            if (d < bestD) { bestD = d; best = i; }
        }
        return best;
    }

    /// <summary>Немедленное применение команды. Возвращает false, если команда недопустима.</summary>
    public bool Command(InputCommand cmd)
    {
        if (Phase != SimPhase.Playing) return false;
        if (!IsHumanSide(cmd.Side)) return false;
        var boys = BoysOf(cmd.Side);
        if (cmd.Index < 0 || cmd.Index >= boys.Count) return false;
        var boy = boys[cmd.Index];
        switch (cmd.Type)
        {
            case CommandType.Grab:
                if (boy.State != BoyState.Ready) return false;
                boy.State = BoyState.Charging;
                boy.Power = 0;
                boy.ChargeTicks = 0;
                MoveBoy(cmd.Side, boy, cmd.X, cmd.Y);
                return true;
            case CommandType.Move:
                if (boy.State != BoyState.Charging) return false;
                MoveBoy(cmd.Side, boy, cmd.X, cmd.Y);
                return true;
            case CommandType.Release:
                if (boy.State != BoyState.Charging) return false;
                if (CountBalls(cmd.Side) < C.MaxSnowballs) SpawnBall(cmd.Side, boy, boy.Power);
                boy.State = BoyState.Throw;
                boy.Steps = C.PlayerThrowSteps;
                boy.Power = 0;
                return true;
            case CommandType.Cancel:
                if (boy.State != BoyState.Charging) return false;
                boy.State = BoyState.Ready;
                boy.Power = 0;
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// Поставить команду в очередь: применится в начале следующего тика и попадёт в лог.
    /// Подряд идущие перемещения одного мальчика схлопываются.
    /// </summary>
    public void QueueInput(InputCommand cmd)
    {
        if (cmd.Type == CommandType.Move && _pending.Count > 0)
        {
            var last = _pending[^1];
            if (last.Type == CommandType.Move && last.Side == cmd.Side && last.Index == cmd.Index)
            {
                _pending[^1] = cmd;
                return;
            }
        }
        _pending.Add(cmd);
    }

    private void ApplyPending()
    {
        if (_pending.Count == 0) return;
        var list = _pending;
        _pending = [];
        foreach (var cmd in list)
        {
            if (Command(cmd)) Log.Add(new InputRecord(Tick, cmd.Side, cmd.Type, cmd.Index, cmd.X, cmd.Y));
        }
    }

    /* ---------- попадания ---------- */

    private static bool EnemyHittable(BoyState s) =>
        s is BoyState.Ready or BoyState.Walk or BoyState.Windup or BoyState.Cock or BoyState.Toss or BoyState.Recover;

    private void HitComputerBoy(Boy e)
    {
        e.Hits++;
        Emit("hit", Side.E, e.X, e.Y, e.Hits);
        if (e.Hits >= C.EnemyHitsToFall)
        {
            e.State = BoyState.Dead;
            Emit("down", Side.E, e.X, e.Y, e.Id);
            ApplyScore(C.ScoreEnemyDown, e.X, e.Y - C.BoyH);
        }
        else if (e.Hits == 1)
        {
            e.State = BoyState.Ow;
            e.Steps = C.EnemyOwSteps;
        }
        else
        {
            e.State = BoyState.Down;
            e.Steps = C.EnemyDownSteps;
        }
    }

    /// <summary>Попадание в мальчика человека (сторона P в соло, любая сторона в дуэли).</summary>
    private void HitHumanBoy(Side side, Boy p)
    {
        p.Hits++;
        Emit("hit", side, p.X, p.Y, p.Hits);
        p.Power = 0;
        if (p.Hits >= C.PlayerHitsToFall)
        {
            p.State = BoyState.Dead;
            Emit("down", side, p.X, p.Y, p.Id);
            if (Mode == SimMode.Solo) ApplyScore(C.ScorePlayerDown, p.X, p.Y - C.BoyH);
        }
        else
        {
            p.State = BoyState.Dazed;
            p.Steps = C.PlayerDazeSteps;
        }
    }

    private static bool Overlaps(Ball ball, Boy boy) =>
        Math.Abs(ball.X - boy.X) <= C.BoyHalfW + C.BallHalf &&
        ball.Y >= boy.Y - C.BoyH - C.BallHalf &&
        ball.Y <= boy.Y + C.BallHalf;

    /// <summary>Столкновение снежка с препятствием или мальчиком. true — снежок погас.</summary>
    private bool CollideBall(Ball b)
    {
        var gy = b.Y + C.HandHeight; // положение снежка на земле
        foreach (var o in Obstacles)
        {
            if (InsideObstacle(o, b.X, gy))
            {
                Emit("blocked", null, b.X, b.Y, (int)o.Kind);
                return true;
            }
        }
        if (b.Owner == Side.P)
        {
            foreach (var e in Enemies)
            {
                if (Mode == SimMode.Duel)
                {
                    if (e.State != BoyState.Dead && Overlaps(b, e)) { HitHumanBoy(Side.E, e); return true; }
                }
                else if (EnemyHittable(e.State) && Overlaps(b, e))
                {
                    HitComputerBoy(e);
                    return true;
                }
            }
        }
        else
        {
            foreach (var p in Player)
            {
                if (p.State != BoyState.Dead && Overlaps(b, p)) { HitHumanBoy(Side.P, p); return true; }
            }
        }
        return false;
    }

    private void StepBalls()
    {
        var alive = new List<Ball>(Balls.Count);
        foreach (var b in Balls)
        {
            if (b.Steps >= b.Range)
            {
                Emit("splat", null, b.X, b.Y, 0);
                continue;
            }
            // Шаг снежка проверяется в два приёма, чтобы быстрый снежок не пролетал сквозь цель.
            var consumed = false;
            for (var k = 0; k < 2 && !consumed; k++)
            {
                b.X += b.Dx / 2;
                b.Y += b.Dy / 2;
                consumed = CollideBall(b);
            }
            b.Steps++;
            if (consumed) Emit("splat", null, b.X, b.Y, 0);
            else alive.Add(b);
        }
        Balls = alive;
    }

    /* ---------- компьютерные мальчики ---------- */

    private void EnemyWalk(Boy e)
    {
        int nx = e.X + e.Dx, ny = e.Y + e.Dy;
        if (BlockedForBody(nx, ny)) // препятствие: останавливается
        {
            e.State = BoyState.Ready;
            return;
        }
        e.X = nx;
        e.Y = ny;
        if (e.X < C.EdgeMargin) { e.Dx = C.EdgeTurnX.X; e.Dy = C.EdgeTurnX.Y; }
        else if (e.Y < C.EdgeMargin) { e.Dx = C.EdgeTurnY.X; e.Dy = C.EdgeTurnY.Y; }
        if (e.X > Diag(e.Y))
        {
            e.X = Diag(e.Y); // за диагональ не заходит: останавливается и готовится бросать
            e.State = BoyState.Windup;
            e.Steps = C.EnemyWindupSteps;
            return;
        }
        e.Steps--;
        if (e.Steps <= 0) e.State = BoyState.Ready;
    }

    private void EnemyStep(Boy e)
    {
        switch (e.State)
        {
            case BoyState.Ready:
            {
                if (e.Wait > 0) { e.Wait--; return; }
                var r = Rng.Int(1, 10);
                if (r == 1)
                {
                    var s = Rng.Int(0, 1) != 0 ? 1 : -1;
                    e.Dx = C.WalkA.X * s; e.Dy = C.WalkA.Y * s;
                    e.Steps = Rng.Int(1, 99);
                    e.State = BoyState.Walk;
                }
                else if (r == 2)
                {
                    var s = Rng.Int(0, 1) != 0 ? 1 : -1;
                    e.Dx = C.WalkB.X * s; e.Dy = C.WalkB.Y * s;
                    e.Steps = 5;
                    e.State = BoyState.Walk;
                }
                else if (r is 3 or 4)
                {
                    e.State = BoyState.Windup;
                    e.Steps = C.EnemyWindupSteps;
                }
                return;
            }
            case BoyState.Walk:
                EnemyWalk(e);
                return;
            case BoyState.Windup:
                if (--e.Steps <= 0)
                {
                    e.State = BoyState.Cock;
                    e.Steps = Rng.Int(6, 15);
                }
                return;
            case BoyState.Cock:
                if (--e.Steps <= 0)
                {
                    if (CountBalls(Side.E) < C.MaxSnowballs)
                    {
                        SpawnBall(Side.E, e, Rng.Int(5, 8));
                        e.State = BoyState.Toss;
                        e.Steps = C.EnemyTossSteps;
                    }
                    else
                    {
                        e.Steps = 1; // нет свободного места для снежка: повторить на следующем шаге
                    }
                }
                return;
            case BoyState.Toss:
                if (--e.Steps <= 0) e.State = BoyState.Ready;
                return;
            case BoyState.Ow:
                if (--e.Steps <= 0) { e.State = BoyState.Recover; e.Steps = C.EnemyRecoverSteps; }
                return;
            case BoyState.Down:
                if (--e.Steps <= 0) { e.State = BoyState.Ow; e.Steps = C.EnemyGetupOwSteps; }
                return;
            case BoyState.Recover:
                if (--e.Steps <= 0) e.State = BoyState.Ready;
                return;
        }
    }

    private static void HumanStep(Boy p)
    {
        if (p.State is BoyState.Dazed or BoyState.Throw)
        {
            if (--p.Steps <= 0) p.State = BoyState.Ready;
        }
    }

    private void StepBoys()
    {
        foreach (var p in Player) HumanStep(p);
        if (Mode == SimMode.Duel)
        {
            foreach (var e in Enemies) HumanStep(e);
        }
        else
        {
            foreach (var e in Enemies) EnemyStep(e);
        }
    }

    /* ---------- окончание раунда ---------- */

    private void CheckEndSolo()
    {
        if (Player.All(p => p.State == BoyState.Dead))
        {
            Phase = SimPhase.Lost;
            Balls = [];
            Emit("lost", null, 0, 0, Round);
        }
        else if (Enemies.All(e => e.State == BoyState.Dead))
        {
            Balls = [];
            if (Round >= C.FinalRound)
            {
                Phase = SimPhase.Won;
                Emit("won", null, 0, 0, Round);
            }
            else
            {
                Phase = SimPhase.RoundWon;
                Emit("roundWon", null, 0, 0, Round);
            }
        }
    }

    /// <summary>Сумма оставшихся «жизней» стороны — для решения раунда по времени.</summary>
    private static int HealthOf(List<Boy> boys)
    {
        var h = 0;
        foreach (var b in boys) if (b.State != BoyState.Dead) h += C.PlayerHitsToFall - b.Hits;
        return h;
    }

    private void CheckEndDuel()
    {
        var pDead = Player.All(p => p.State == BoyState.Dead);
        var eDead = Enemies.All(e => e.State == BoyState.Dead);
        var timeout = RoundTicks >= C.DuelRoundMaxTicks;
        if (!pDead && !eDead && !timeout) return;
        Side? winner = null;
        if (pDead && !eDead) winner = Side.E;
        else if (eDead && !pDead) winner = Side.P;
        else if (!pDead && !eDead)
        {
            var hp = HealthOf(Player);
            var he = HealthOf(Enemies);
            winner = hp > he ? Side.P : he > hp ? Side.E : null;
        }
        Balls = [];
        Winner = winner;
        if (winner == Side.P) WinsP++;
        else if (winner == Side.E) WinsE++;
        Side? matchWinner = WinsP >= C.DuelWinsToMatch ? Side.P : WinsE >= C.DuelWinsToMatch ? Side.E : null;
        if (matchWinner is not null || Round >= C.DuelMaxRounds)
        {
            Phase = SimPhase.MatchOver;
            Winner = matchWinner ?? (WinsP > WinsE ? Side.P : WinsE > WinsP ? Side.E : null);
            Emit("matchOver", Winner, 0, 0, Round);
        }
        else
        {
            Phase = SimPhase.RoundWon;
            Emit("roundEnd", winner, 0, 0, Round);
        }
    }

    /// <summary>Один тик симуляции (1/60 с).</summary>
    public void Step()
    {
        if (Phase != SimPhase.Playing) return;
        Tick++;
        RoundTicks++;
        ApplyPending();
        foreach (var boys in (List<Boy>[])[Player, Enemies])
        {
            foreach (var p in boys)
            {
                if (p.State != BoyState.Charging) continue;
                p.ChargeTicks++;
                if (p.ChargeTicks % C.ChargeTicks == 0 && p.Power < C.MaxPower) p.Power++;
            }
        }
        if (Tick % C.SnowballTicks == 0) StepBalls();
        if (Tick % C.BehaviorTicks == 0) StepBoys();
        if (Mode == SimMode.Duel) CheckEndDuel();
        else CheckEndSolo();
    }

    /// <summary>Хеш состояния (FNV-1a) — совпадает со stateHash() в sim.js.</summary>
    public uint StateHash()
    {
        var h = 0x811c9dc5u;
        void Mix(int v) => h = unchecked((h ^ (uint)v) * 0x01000193u);

        Mix(Tick); Mix(Round); Mix(Score); Mix(unchecked((int)Rng.S)); Mix((int)Phase);
        foreach (var o in Obstacles) { Mix(o.X); Mix(o.Y); }
        foreach (var p in Player) { Mix(p.X); Mix(p.Y); Mix((int)p.State); Mix(p.Hits); Mix(p.Power); Mix(p.Steps); }
        foreach (var e in Enemies) { Mix(e.X); Mix(e.Y); Mix((int)e.State); Mix(e.Hits); Mix(e.Steps); Mix(e.Wait); Mix(e.Dx); Mix(e.Dy); }
        foreach (var b in Balls) { Mix(b.X); Mix(b.Y); Mix(b.Steps); Mix(b.Range); }
        if (Mode == SimMode.Duel)
        {
            Mix(WinsP); Mix(WinsE); Mix(RoundTicks);
            foreach (var e in Enemies) Mix(e.Power);
        }
        return h;
    }
}
