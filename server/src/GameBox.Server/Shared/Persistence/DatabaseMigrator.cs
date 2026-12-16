using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace GameBox.Server.Shared.Persistence;

/// <summary>Применение миграций EF Core при старте сервера; без PostgreSQL (база в памяти) схема создаётся по модели.</summary>
public static class DatabaseMigrator
{
    public static async Task MigrateAsync(IServiceProvider services, ILogger logger, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<GameBoxDbContext>();
        if (!db.Database.IsRelational())
        {
            await db.Database.EnsureCreatedAsync(ct);
            logger.LogWarning("ConnectionStrings:GameBox не задана: рекорды по нику и история матчей хранятся в памяти до перезапуска");
            return;
        }
        // база может ещё подниматься (compose стартует сервисы параллельно): несколько попыток
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var pending = (await db.Database.GetPendingMigrationsAsync(ct)).ToList();
                await db.Database.MigrateAsync(ct);
                foreach (var m in pending) logger.LogInformation("Применена миграция {Migration}", m);
                return;
            }
            catch (NpgsqlException e) when (attempt < 10)
            {
                logger.LogWarning("База недоступна ({Message}), попытка {Attempt}", e.Message, attempt);
                await Task.Delay(TimeSpan.FromSeconds(Math.Min(10, attempt * 2)), ct);
            }
        }
    }
}
