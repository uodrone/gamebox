namespace GameBox.Server.Features.Matches.Entities;

/// <summary>Участник матча на своём месте.</summary>
public sealed class MatchPlayer
{
    private MatchPlayer()
    {
    }

    public MatchPlayer(int seat, string playerId, string nick, bool isGuest)
    {
        Seat = seat;
        PlayerId = playerId;
        Nick = nick;
        IsGuest = isGuest;
    }

    public Guid MatchId { get; private set; }

    public int Seat { get; private set; }

    public string PlayerId { get; private set; } = "";

    public string Nick { get; private set; } = "";

    public bool IsGuest { get; private set; }

    public const string ErasedId = "erased";
    public const string ErasedNick = "Удалённый игрок";

    /// <summary>Аккаунт игрока удалён: в истории матча остаются только место и итог.</summary>
    public void Anonymize()
    {
        PlayerId = ErasedId;
        Nick = ErasedNick;
    }
}
