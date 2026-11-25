namespace GameBox.Server.Tests;

/// <summary>Те же правила рекордов по нику на настоящем PostgreSQL 15 со схемой из миграций (индексы, сравнение строк).</summary>
public sealed class PostgresNickScoreTests(PostgresDatabaseFixture db) : NickScoreContractTests, IClassFixture<PostgresDatabaseFixture>, IAsyncLifetime
{
    private PersistenceHarness? _harness;

    protected override PersistenceHarness Harness
    {
        get
        {
            Skip.If(db.ConnectionString is null, db.SkipReason);
            return _harness ??= new PersistenceHarness(o => db.Configure(o), NewSeason(), UseFakeReplay);
        }
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        if (_harness is not null) await _harness.DisposeAsync();
    }
}
