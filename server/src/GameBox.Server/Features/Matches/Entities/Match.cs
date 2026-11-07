namespace GameBox.Server.Features.Matches.Entities;

/// <summary>Завершённый матч; итог фиксирует сервер. Ranked — все участники с аккаунтом.</summary>
public sealed class Match
{
    private Match()
    {
    }

    public Match(Guid id, string game, string mode, string roomCode, int? winnerSeat, int[] scores, int durationTicks,
        string gameVersion, bool ranked, DateTimeOffset finishedAt, IEnumerable<MatchPlayer> players)
    {
        Id = id;
        Game = game;
        Mode = mode;
        RoomCode = roomCode;
        WinnerSeat = winnerSeat;
        Scores = scores;
        DurationTicks = durationTicks;
        GameVersion = gameVersion;
        Ranked = ranked;
        FinishedAt = finishedAt;
        Players = players.ToList();
    }

    public Guid Id { get; private set; }

    public string Game { get; private set; } = "";

    public string Mode { get; private set; } = "";

    public string RoomCode { get; private set; } = "";

    public int? WinnerSeat { get; private set; }

    public int[] Scores { get; private set; } = [];

    public int DurationTicks { get; private set; }

    public string GameVersion { get; private set; } = "";

    public bool Ranked { get; private set; }

    public DateTimeOffset FinishedAt { get; private set; }

    public List<MatchPlayer> Players { get; private set; } = [];
}
