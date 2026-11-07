using System.Text.Json;
using GameBox.Games.SnowCraft.Simulation;

namespace GameBox.Games.SnowCraft.Tests;

/// <summary>Общие тестовые векторы (shared/test-vectors/snowcraft/vectors.json), записанные JS-симуляцией.</summary>
public sealed class VectorFile
{
    private static readonly Lazy<IReadOnlyList<Vector>> Cache = new(Load);

    public static IReadOnlyList<Vector> All => Cache.Value;

    public static string FindPath()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "shared", "test-vectors", "snowcraft", "vectors.json");
            if (File.Exists(candidate)) return candidate;
            dir = dir.Parent;
        }
        throw new FileNotFoundException("Не найден shared/test-vectors/snowcraft/vectors.json");
    }

    private static IReadOnlyList<Vector> Load()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(FindPath()));
        var list = new List<Vector>();
        foreach (var v in doc.RootElement.GetProperty("vectors").EnumerateArray())
        {
            var log = v.GetProperty("log").EnumerateArray()
                .Select(row => InputRecord.FromArray(row.EnumerateArray().Select(x => x.GetInt32()).ToArray()))
                .ToList();
            var checkpoints = v.GetProperty("checkpoints").EnumerateArray()
                .Select(c => (Tick: c[0].GetInt32(), Hash: c[1].GetUInt32()))
                .ToList();
            var f = v.GetProperty("final");
            var wins = f.GetProperty("wins");
            list.Add(new Vector(
                v.GetProperty("name").GetString()!,
                v.GetProperty("mode").GetString() == "duel" ? SimMode.Duel : SimMode.Solo,
                v.GetProperty("seed").GetUInt32(),
                v.GetProperty("endTick").GetInt32(),
                log,
                checkpoints,
                new ReplayResult(
                    f.GetProperty("score").GetInt32(),
                    f.GetProperty("round").GetInt32(),
                    PhaseOf(f.GetProperty("phase").GetString()!),
                    f.GetProperty("tick").GetInt32(),
                    f.GetProperty("hash").GetUInt32(),
                    wins.GetProperty("p").GetInt32(),
                    wins.GetProperty("e").GetInt32())));
        }
        return list;
    }

    private static SimPhase PhaseOf(string s) => s switch
    {
        "idle" => SimPhase.Idle,
        "playing" => SimPhase.Playing,
        "roundWon" => SimPhase.RoundWon,
        "lost" => SimPhase.Lost,
        "won" => SimPhase.Won,
        "matchOver" => SimPhase.MatchOver,
        _ => throw new InvalidDataException($"Неизвестная фаза {s}"),
    };

    public sealed record Vector(
        string Name, SimMode Mode, uint Seed, int EndTick,
        IReadOnlyList<InputRecord> Log, IReadOnlyList<(int Tick, uint Hash)> Checkpoints, ReplayResult Final);
}
