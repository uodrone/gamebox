using GameBox.Games.SnowCraft.Simulation;

namespace GameBox.Games.SnowCraft.Tests;

/// <summary>Детерминизм: C#-эталон даёт те же хеши состояния, что и JS-порт, на общих векторах.</summary>
public sealed class VectorTests
{
    public static TheoryData<string> Names()
    {
        var data = new TheoryData<string>();
        foreach (var v in VectorFile.All) data.Add(v.Name);
        return data;
    }

    [Fact]
    public void VectorsFileIsNotEmpty() => Assert.True(VectorFile.All.Count >= 5);

    [Theory]
    [MemberData(nameof(Names))]
    public void ReplayMatchesJsCheckpointsAndFinal(string name)
    {
        var v = VectorFile.All.Single(x => x.Name == name);
        var expected = v.Checkpoints.ToDictionary(c => c.Tick, c => c.Hash);
        var seen = 0;
        string? firstMismatch = null;
        var result = SnowCraftSim.Replay(new ReplayRequest(v.Seed, v.Mode, v.Log, v.EndTick), (tick, hash) =>
        {
            if (!expected.TryGetValue(tick, out var want)) return;
            seen++;
            if (want != hash && firstMismatch is null) firstMismatch = $"тик {tick}: ожидался {want}, получен {hash}";
        });
        Assert.Null(firstMismatch);
        Assert.Equal(v.Checkpoints.Count, seen);
        Assert.Equal(v.Final, result);
    }

    [Fact]
    public void LiveRunReproducesItsOwnLog()
    {
        // Живой прогон с очередью ввода записывает лог, по которому Replay даёт тот же хеш.
        var sim = new SnowCraftSim(31, SimMode.Duel);
        sim.StartRound(1);
        var rng = new Rng(9);
        while (sim.Tick < 4000 && sim.Phase is SimPhase.Playing or SimPhase.RoundWon)
        {
            if (sim.Phase == SimPhase.RoundWon) { sim.AdvanceRound(); continue; }
            foreach (var side in new[] { Side.P, Side.E })
            {
                var i = rng.Int(0, 2);
                var b = sim.BoysOf(side)[i];
                var type = (CommandType)rng.Int(0, 2);
                sim.QueueInput(new InputCommand(side, type, i, b.X + rng.Int(0, 20) - 10, b.Y + rng.Int(0, 20) - 10));
            }
            sim.Step();
            sim.Events.Clear();
        }
        var replay = SnowCraftSim.Replay(new ReplayRequest(31, SimMode.Duel, sim.Log, sim.Tick));
        Assert.Equal(sim.StateHash(), replay.Hash);
        Assert.NotEmpty(sim.Log);
    }
}
