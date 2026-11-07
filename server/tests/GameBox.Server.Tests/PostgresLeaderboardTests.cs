namespace GameBox.Server.Tests;

/// <summary>Тот же контракт таблиц на настоящем PostgreSQL 15 со схемой из миграций EF Core.</summary>
public sealed class PostgresLeaderboardTests(PostgresDatabaseFixture db) : LeaderboardContractTests, IClassFixture<PostgresDatabaseFixture>, IAsyncLifetime
{
    private PersistenceHarness? _harness;

    protected override PersistenceHarness Harness
    {
        get
        {
            Skip.If(db.ConnectionString is null, db.SkipReason);
            return _harness ??= new PersistenceHarness(o => db.Configure(o));
        }
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        if (_harness is not null) await _harness.DisposeAsync();
    }
}
