namespace GameBox.Identity.Shared.Persistence;

/// <summary>Граница транзакции сценария: сервис сохраняет изменения один раз в конце.</summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
