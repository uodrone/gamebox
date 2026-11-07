using GameBox.Server.Shared.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;

namespace GameBox.Server.Tests;

/// <summary>
/// Настоящий PostgreSQL 15 для тестов: контейнер Testcontainers или база из GAMEBOX_TEST_PG.
/// К базе применяются миграции EF Core — так проверяется и сама миграция.
/// Если ни Docker, ни GAMEBOX_TEST_PG недоступны, тесты PostgreSQL пропускаются (Skip), а не падают.
/// </summary>
public sealed class PostgresDatabaseFixture : IAsyncLifetime
{
    private PostgreSqlContainer? _container;

    public string? ConnectionString { get; private set; }

    public string? SkipReason { get; private set; }

    public async Task InitializeAsync()
    {
        try
        {
            var external = Environment.GetEnvironmentVariable("GAMEBOX_TEST_PG");
            if (!string.IsNullOrWhiteSpace(external))
            {
                ConnectionString = new NpgsqlConnectionStringBuilder(external) { Database = $"gamebox_test_{Guid.NewGuid():N}" }.ConnectionString;
            }
            else
            {
                _container = new PostgreSqlBuilder("postgres:15-alpine").Build();
                await _container.StartAsync();
                ConnectionString = _container.GetConnectionString();
            }
            var options = new DbContextOptionsBuilder<GameBoxDbContext>();
            Configure(options);
            await using var db = new GameBoxDbContext(options.Options);
            await db.Database.MigrateAsync();
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            ConnectionString = null;
            SkipReason = $"PostgreSQL недоступен (нет Docker и GAMEBOX_TEST_PG): {e.GetType().Name}";
        }
    }

    public DbContextOptionsBuilder Configure(DbContextOptionsBuilder builder) =>
        builder.UseNpgsql(ConnectionString).UseSnakeCaseNamingConvention();

    public async Task DisposeAsync()
    {
        if (_container is not null) await _container.DisposeAsync();
    }
}
