using Microsoft.EntityFrameworkCore;

namespace GameBox.Server.Tests;

/// <summary>Рекорды по нику на базе EF в памяти.</summary>
public sealed class InMemoryNickScoreTests : NickScoreContractTests, IAsyncLifetime
{
    private static readonly string DatabaseName = $"nick-{Guid.NewGuid():N}";

    private readonly PersistenceHarness _harness = new(o => o.UseInMemoryDatabase(DatabaseName), NewSeason(), UseFakeReplay);

    protected override PersistenceHarness Harness => _harness;

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync() => await _harness.DisposeAsync();
}
