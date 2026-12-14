using GameBox.Abstractions;
using GameBox.Games.SnowCraft.Simulation;

namespace GameBox.Games.SnowCraft.Module;

/// <summary>Игровой модуль SnowCraft: дуэль по сети и серверная проверка соло-прогонов.</summary>
public sealed class SnowCraftModule : IGameModule
{
    /// <summary>Версия симуляции: должна совпадать с SnowCraftGame.SIM_VERSION на клиенте.</summary>
    public const int SimVersion = 3;

    /// <summary>Предел длины лога ввода при проверке (защита от перегрузки).</summary>
    public const int MaxLogEntries = 250_000;

    /// <summary>Предел длины прогона с запасом: 10 раундов соло-игры укладываются в него многократно.</summary>
    public const int MaxReplayTicks = 60 * 60 * 200;

    public GameModuleInfo Info { get; } = new(
        Id: "snowcraft",
        Version: $"{SimVersion}.0.0",
        Modes: [new GameModeInfo("duel", Seats: 2, Ranked: true)],
        TickRate: SnowCraftConfig.TicksPerSec,
        SnapshotEvery: 3);

    public IGameRoom CreateRoom(RoomOptions options, IRoomContext context) => options.Mode switch
    {
        "duel" => new SnowCraftDuelRoom(options, context, Info.Version),
        _ => throw new ArgumentException($"SnowCraft не поддерживает сетевой режим '{options.Mode}'", nameof(options)),
    };

    public VerifyResult Verify(VerifyRequest request)
    {
        if (request.Mode != "solo") return Reject("unsupported_mode");
        if (request.Version != SimVersion) return Reject("version_mismatch");
        if (request.EndTick is <= 0 or > MaxReplayTicks) return Reject("bad_end_tick");
        if (request.Log.Count > MaxLogEntries) return Reject("log_too_long");

        var log = new List<InputRecord>(request.Log.Count);
        var lastTick = 0;
        foreach (var row in request.Log)
        {
            InputRecord rec;
            try { rec = InputRecord.FromArray(row); }
            catch (ArgumentException) { return Reject("bad_log_entry"); }
            if (rec.Side != Side.P || rec.Tick < lastTick || rec.Tick > request.EndTick) return Reject("bad_log_entry");
            lastTick = rec.Tick;
            log.Add(rec);
        }

        var result = SnowCraftSim.Replay(new ReplayRequest(request.Seed, SimMode.Solo, log, request.EndTick));
        var phase = result.Phase.ToString();
        if (result.Tick != request.EndTick) return new VerifyResult(false, result.Score, result.Round, phase, "replay_ended_early");
        if (result.Phase is not (SimPhase.Lost or SimPhase.Won)) return new VerifyResult(false, result.Score, result.Round, phase, "game_not_finished");
        if (result.Score != request.ClaimedScore) return new VerifyResult(false, result.Score, result.Round, phase, "score_mismatch");
        return new VerifyResult(true, result.Score, result.Round, phase, null);

        static VerifyResult Reject(string reason) => new(false, 0, 0, nameof(SimPhase.Idle), reason);
    }
}
