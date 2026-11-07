using DbUp;
using Npgsql;

namespace GameBox.Server.Persistence;

/// <summary>Миграции схемы (DbUp, SQL-скрипты в Persistence/Migrations, по одному разу каждый).</summary>
public static class DatabaseMigrator
{
    public static void Migrate(string connectionString, ILogger logger, bool createDatabase)
    {
        // База может ещё подниматься (compose стартует сервисы параллельно): несколько попыток.
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                if (createDatabase) EnsureDatabase.For.PostgresqlDatabase(connectionString);
                var upgrader = DeployChanges.To
                    .PostgresqlDatabase(connectionString)
                    .WithScriptsEmbeddedInAssembly(typeof(DatabaseMigrator).Assembly, name => name.Contains(".Persistence.Migrations.", StringComparison.Ordinal))
                    .WithTransactionPerScript()
                    .LogToNowhere()
                    .Build();
                var result = upgrader.PerformUpgrade();
                if (!result.Successful) throw new InvalidOperationException($"Миграция {result.ErrorScript?.Name} не применилась", result.Error);
                foreach (var s in result.Scripts) logger.LogInformation("Применена миграция {Script}", s.Name);
                return;
            }
            catch (NpgsqlException e) when (attempt < 10)
            {
                logger.LogWarning("База недоступна ({Message}), попытка {Attempt}", e.Message, attempt);
                Thread.Sleep(TimeSpan.FromSeconds(Math.Min(10, attempt * 2)));
            }
        }
    }
}
