using GameBox.Abstractions;
using GameBox.Games.SnowCraft.Module;
using GameBox.Games.SnowCraft.Simulation;
using GameBox.Games.SnowCraft.Tests;

namespace GameBox.Server.Tests;

/// <summary>Серверная проверка соло-результата повторным прогоном лога (FR-4).</summary>
public sealed class SoloVerifyTests
{
    private static readonly SnowCraftModule Module = new();

    private static VectorFile.Vector Finished => VectorFile.All.Single(v => v.Name == "solo-finished-lost");

    private static VerifyRequest RequestFrom(VectorFile.Vector v, int? score = null, IReadOnlyList<int[]>? log = null, int version = SnowCraftModule.SimVersion) =>
        new("solo", v.Seed, v.EndTick, log ?? v.Log.Select(r => r.ToArray()).ToList(), score ?? v.Final.Score, version);

    [Fact]
    public void Честный_прогон_принимается()
    {
        var r = Module.Verify(RequestFrom(Finished));
        Assert.True(r.Accepted, r.Reason);
        Assert.Equal(Finished.Final.Score, r.Score);
        Assert.Equal(nameof(SimPhase.Lost), r.Phase);
    }

    [Fact]
    public void Завышенный_счёт_отклоняется()
    {
        var r = Module.Verify(RequestFrom(Finished, score: Finished.Final.Score + 100));
        Assert.False(r.Accepted);
        Assert.Equal("score_mismatch", r.Reason);
    }

    [Fact]
    public void Подделанный_лог_не_даёт_заявленный_итог()
    {
        // «бросков не было»: тот же seed, но без единого броска — заявленный итог не воспроизводится
        var forged = Finished.Log.Where(r => r.Type != CommandType.Release).Select(r => r.ToArray()).ToList();
        var r = Module.Verify(RequestFrom(Finished, log: forged));
        Assert.False(r.Accepted);
    }

    [Fact]
    public void Незаконченная_партия_отклоняется()
    {
        var v = VectorFile.All.Single(x => x.Name == "solo-seed42");
        var r = Module.Verify(RequestFrom(v));
        Assert.False(r.Accepted);
        Assert.Equal("game_not_finished", r.Reason);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(99)]
    public void Другая_версия_симуляции_отклоняется(int version)
    {
        var r = Module.Verify(RequestFrom(Finished, version: version));
        Assert.Equal("version_mismatch", r.Reason);
    }

    [Fact]
    public void Ввод_за_вторую_сторону_в_соло_отклоняется()
    {
        var log = Finished.Log.Select(r => r.ToArray()).ToList();
        log[0][1] = (int)Side.E;
        Assert.Equal("bad_log_entry", Module.Verify(RequestFrom(Finished, log: log)).Reason);
    }

    [Fact]
    public void Лог_не_по_порядку_отклоняется()
    {
        var log = Finished.Log.Select(r => r.ToArray()).ToList();
        (log[0], log[^1]) = (log[^1], log[0]);
        Assert.Equal("bad_log_entry", Module.Verify(RequestFrom(Finished, log: log)).Reason);
    }
}
