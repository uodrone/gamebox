namespace GameBox.Server.Features.Leaderboards.Entities;

/// <summary>Игрок с аккаунтом: ссылка на Identity (player_id = sub) и кеш ника. Гости сюда не попадают.</summary>
public sealed class Player
{
    private Player()
    {
    }

    public Player(string playerId, string nick, DateTimeOffset now)
    {
        PlayerId = playerId;
        Nick = nick;
        CreatedAt = now;
        UpdatedAt = now;
    }

    public string PlayerId { get; private set; } = "";

    public string Nick { get; private set; } = "";

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Обновить кеш ника, если он изменился в Identity.</summary>
    public void Rename(string nick, DateTimeOffset now)
    {
        if (Nick == nick) return;
        Nick = nick;
        UpdatedAt = now;
    }
}
