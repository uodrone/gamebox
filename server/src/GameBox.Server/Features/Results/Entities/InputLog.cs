namespace GameBox.Server.Features.Results.Entities;

/// <summary>Лог ввода забега: seed и сжатый лог (тик, действие), по которому результат воспроизводится (ТЗ 11).</summary>
public sealed class InputLog
{
    private InputLog()
    {
    }

    public InputLog(Guid id, string game, string mode, string playerId, uint seed, int endTick, int gameVersion,
        int entries, int claimedScore, byte[] log, DateTimeOffset createdAt)
    {
        Id = id;
        Game = game;
        Mode = mode;
        PlayerId = playerId;
        Seed = seed;
        EndTick = endTick;
        GameVersion = gameVersion;
        Entries = entries;
        ClaimedScore = claimedScore;
        Log = log;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }

    public string Game { get; private set; } = "";

    public string Mode { get; private set; } = "";

    public string PlayerId { get; private set; } = "";

    public long Seed { get; private set; }

    public int EndTick { get; private set; }

    public int GameVersion { get; private set; }

    public int Entries { get; private set; }

    public int ClaimedScore { get; private set; }

    /// <summary>Лог в формате InputLogCodec (varint + Brotli).</summary>
    public byte[] Log { get; private set; } = [];

    public DateTimeOffset CreatedAt { get; private set; }
}
