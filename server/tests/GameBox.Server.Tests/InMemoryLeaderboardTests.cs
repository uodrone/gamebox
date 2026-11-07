using Microsoft.EntityFrameworkCore;

namespace GameBox.Server.Tests;

/// <summary>Контракт таблиц на базе EF в памяти (режим разработки без PostgreSQL).</summary>
public sealed class InMemoryLeaderboardTests : LeaderboardContractTests, IAsyncLifetime
{
    private static readonly string DatabaseName = $"lb-{Guid.NewGuid():N}";

    private readonly PersistenceHarness _harness = new(o => o.UseInMemoryDatabase(DatabaseName));

    protected override PersistenceHarness Harness => _harness;

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await _harness.DisposeAsync();
}
