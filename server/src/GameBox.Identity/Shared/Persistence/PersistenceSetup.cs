using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace GameBox.Identity.Shared.Persistence;

/// <summary>База Identity: PostgreSQL при заданной строке подключения, иначе база в памяти (разработка, тесты).</summary>
public static class PersistenceSetup
{
    public const string ConnectionName = "Identity";

    public static IServiceCollection AddIdentityPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionName);
        var memoryName = $"identity-{Guid.NewGuid():N}";
        services.AddDbContext<IdentityDb>(options =>
        {
            if (string.IsNullOrWhiteSpace(connectionString)) options.UseInMemoryDatabase(memoryName);
            else options.UseNpgsql(connectionString).UseSnakeCaseNamingConvention();
            options.UseOpenIddict();
        });
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<IdentityDb>());
        services.AddHealthChecks().AddDbContextCheck<IdentityDb>("database");
        return services;
    }

    /// <summary>Миграции EF Core при старте; без PostgreSQL схема создаётся по модели.</summary>
    public static async Task MigrateAsync(IServiceProvider services, ILogger logger, CancellationToken ct = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityDb>();
        if (!db.Database.IsRelational())
        {
            await db.Database.EnsureCreatedAsync(ct);
            logger.LogWarning("ConnectionStrings:Identity не задана: аккаунты хранятся в памяти до перезапуска");
            return;
        }
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await db.Database.MigrateAsync(ct);
                return;
            }
            catch (NpgsqlException e) when (attempt < 10)
            {
                logger.LogWarning("База Identity недоступна ({Message}), попытка {Attempt}", e.Message, attempt);
                await Task.Delay(TimeSpan.FromSeconds(Math.Min(10, attempt * 2)), ct);
            }
        }
    }
}
