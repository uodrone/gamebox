namespace GameBox.Server.Features.Leaderboards.Entities;

/// <summary>
/// Отметка об удалённом аккаунте: его данные стёрты, а новые результаты по ещё действующему токену
/// (до 15 минут после удаления) в таблицы не попадают. Хранится только непрозрачный идентификатор из Identity.
/// </summary>
public sealed class ErasedPlayer
{
    private ErasedPlayer()
    {
    }

    public ErasedPlayer(string playerId, DateTimeOffset erasedAt)
    {
        PlayerId = playerId;
        ErasedAt = erasedAt;
    }

    public string PlayerId { get; private set; } = "";

    public DateTimeOffset ErasedAt { get; private set; }
}
