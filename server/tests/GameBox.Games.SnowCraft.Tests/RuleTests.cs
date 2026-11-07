using GameBox.Games.SnowCraft.Simulation;
using C = GameBox.Games.SnowCraft.Simulation.SnowCraftConfig;

namespace GameBox.Games.SnowCraft.Tests;

public sealed class RuleTests
{
    [Fact]
    public void RngMatchesJs()
    {
        // Значения получены запуском rng.js: new Rng(1).next32() ×5; new Rng(4000000000).int(1, 10) ×3.
        var r = new Rng(1);
        Assert.Equal([2693262067u, 11749833u, 2265367787u, 4213581821u, 4159151403u],
            Enumerable.Range(0, 5).Select(_ => r.Next32()).ToArray());
        var q = new Rng(4000000000);
        Assert.Equal([4, 10, 4], Enumerable.Range(0, 3).Select(_ => q.Int(1, 10)).ToArray());
    }

    [Fact]
    public void ScoreNeverGoesBelowZero()
    {
        var g = new SnowCraftSim(1);
        g.StartRound(1);
        g.ApplyScore(C.ScorePlayerDown);
        Assert.Equal(0, g.Score);
        g.ApplyScore(C.ScoreEnemyDown);
        g.ApplyScore(C.ScorePlayerDown);
        Assert.Equal(5, g.Score);
    }

    [Fact]
    public void SoloRoundHasTwoPlusNEnemies()
    {
        foreach (var round in new[] { 1, 7, 20 })
        {
            var g = new SnowCraftSim(5);
            g.StartRound(round);
            Assert.Equal(2 + round, g.Enemies.Count);
            Assert.Equal(3, g.Player.Count);
            Assert.All(g.Enemies, e => Assert.True(e.X <= SnowCraftSim.Diag(e.Y)));
        }
    }

    /// <summary>Выстрел снизу-справа по цели (ex, ey): мальчик стороны P встаёт так, чтобы снежок прошёл через середину цели.</summary>
    private static void Shoot(SnowCraftSim g, int boy, int ex, int ey)
    {
        const int x0 = 880;
        var y0 = ey - C.BoyH / 2 + C.HandHeight + (x0 - ex) / 2;
        Assert.True(g.Command(new InputCommand(Side.P, CommandType.Grab, boy, x0, y0)));
        for (var i = 0; i < 8 * C.ChargeTicks; i++) g.Step();
        Assert.True(g.Command(new InputCommand(Side.P, CommandType.Release, boy, 0, 0)));
        for (var i = 0; i < 120; i++) g.Step();
    }

    [Fact]
    public void SoloEnemyFallsOnThirdHit()
    {
        var g = new SnowCraftSim(1);
        g.StartRound(1);
        g.Obstacles.Clear();
        var target = g.Enemies[0];
        target.X = 400; target.Y = 300; target.Wait = 1_000_000;
        // остальные мальчики компьютера бездействуют вдали, чтобы раунд не закончился
        for (var i = 1; i < g.Enemies.Count; i++)
        {
            g.Enemies[i].X = 100; g.Enemies[i].Y = 120 + i * 40; g.Enemies[i].State = BoyState.Ow; g.Enemies[i].Steps = 1_000_000;
        }
        Shoot(g, 0, 400, 300);
        Assert.Equal(1, target.Hits);
        target.State = BoyState.Ready; target.Wait = 1_000_000;
        Shoot(g, 1, 400, 300);
        Assert.Equal(2, target.Hits);
        Assert.NotEqual(BoyState.Dead, target.State);
        target.State = BoyState.Ready; target.Wait = 1_000_000;
        Shoot(g, 2, 400, 300);
        Assert.Equal(BoyState.Dead, target.State);
        Assert.Equal(C.ScoreEnemyDown, g.Score);
    }

    [Fact]
    public void DuelBoyFallsOnSecondHitWithoutScore()
    {
        var g = new SnowCraftSim(3, SimMode.Duel);
        g.StartRound(1);
        g.Obstacles.Clear();
        var target = g.Enemies[0];
        target.X = 400; target.Y = 300;
        Shoot(g, 0, 400, 300);
        Assert.Equal(BoyState.Dazed, target.State);
        Shoot(g, 1, 400, 300);
        Assert.Equal(BoyState.Dead, target.State);
        Assert.Equal(0, g.Score);
    }

    [Fact]
    public void DuelSecondSideIsControllableOnlyInDuel()
    {
        var solo = new SnowCraftSim(1);
        solo.StartRound(1);
        Assert.False(solo.Command(new InputCommand(Side.E, CommandType.Grab, 0, 100, 100)));

        var duel = new SnowCraftSim(1, SimMode.Duel);
        duel.StartRound(1);
        var b = duel.Enemies[0];
        Assert.True(duel.Command(new InputCommand(Side.E, CommandType.Grab, 0, b.X, b.Y)));
        Assert.Equal(BoyState.Charging, b.State);
        // за диагональ не заходит
        Assert.True(duel.Command(new InputCommand(Side.E, CommandType.Move, 0, 5000, b.Y)));
        Assert.True(b.X <= SnowCraftSim.Diag(b.Y) - 16);
    }

    [Fact]
    public void DuelMatchEndsAfterTwoWins()
    {
        var g = new SnowCraftSim(8, SimMode.Duel);
        g.StartRound(1);
        foreach (var e in g.Enemies) e.State = BoyState.Dead;
        g.Step();
        Assert.Equal(SimPhase.RoundWon, g.Phase);
        Assert.Equal(1, g.WinsP);
        g.AdvanceRound();
        foreach (var e in g.Enemies) e.State = BoyState.Dead;
        g.Step();
        Assert.Equal(SimPhase.MatchOver, g.Phase);
        Assert.Equal(Side.P, g.Winner);
    }

    [Fact]
    public void InputRecordRoundTrip()
    {
        var rec = new InputRecord(12, Side.E, CommandType.Move, 2, 300, 150);
        Assert.Equal(rec, InputRecord.FromArray(rec.ToArray()));
        Assert.Throws<ArgumentException>(() => InputRecord.FromArray([1, 7, 0, 0, 0, 0]));
    }
}
