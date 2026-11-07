namespace GameBox.Identity.Features.Erasure.Entities;

/// <summary>
/// Задание «стереть данные игрока в GameBox» (outbox): создаётся в одной транзакции с удалением аккаунта,
/// доставляется фоновым процессом с повторами, пока сервер игр не подтвердит.
/// </summary>
public sealed class PendingErasure
{
    public static readonly TimeSpan FirstRetry = TimeSpan.FromSeconds(10);
    public static readonly TimeSpan MaxRetry = TimeSpan.FromHours(1);

    private PendingErasure()
    {
    }

    public PendingErasure(string playerId, DateTimeOffset now)
    {
        Id = Guid.CreateVersion7();
        PlayerId = playerId;
        CreatedAt = now;
        NextAttemptAt = now;
    }

    public Guid Id { get; private set; }

    /// <summary>sub удалённого аккаунта — единственная связь с данными GameBox.</summary>
    public string PlayerId { get; private set; } = "";

    public DateTimeOffset CreatedAt { get; private set; }

    public int Attempts { get; private set; }

    public DateTimeOffset NextAttemptAt { get; private set; }

    public string? LastError { get; private set; }

    public DateTimeOffset? DeliveredAt { get; private set; }

    public void MarkDelivered(DateTimeOffset now)
    {
        Attempts++;
        DeliveredAt = now;
        LastError = null;
    }

    /// <summary>Неудача: следующая попытка с экспоненциальной паузой 10 с, 20 с, 40 с… не реже раза в час.</summary>
    public void MarkFailed(string error, DateTimeOffset now)
    {
        Attempts++;
        LastError = error.Length > 500 ? error[..500] : error;
        var delay = TimeSpan.FromTicks(Math.Min(MaxRetry.Ticks, FirstRetry.Ticks * (1L << Math.Min(Attempts - 1, 20))));
        NextAttemptAt = now + delay;
    }
}
