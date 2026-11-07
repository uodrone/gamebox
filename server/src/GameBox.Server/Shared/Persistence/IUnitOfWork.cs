namespace GameBox.Server.Shared.Persistence;

/// <summary>
/// Граница транзакции сценария: репозитории только добавляют, читают и меняют сущности,
/// а сервис один раз в конце сценария сохраняет всё вместе.
/// </summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
