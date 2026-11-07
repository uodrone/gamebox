using Microsoft.EntityFrameworkCore;

namespace GameBox.Server.Shared.Persistence;

/// <summary>Регистрация базы: PostgreSQL 15 при заданной строке подключения, иначе база в памяти (разработка без БД, тесты).</summary>
public static class PersistenceSetup
{
    public const string ConnectionName = "GameBox";

    public static IServiceCollection AddGameBoxPersistence(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString(ConnectionName);
        var memoryName = $"gamebox-{Guid.NewGuid():N}"; // своя база в памяти на каждый процесс/тестовый сервер
        services.AddDbContext<GameBoxDbContext>(options =>
        {
            if (string.IsNullOrWhiteSpace(connectionString)) options.UseInMemoryDatabase(memoryName);
            else options.UseNpgsql(connectionString).UseSnakeCaseNamingConvention();
        });
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<GameBoxDbContext>());
        services.AddHealthChecks().AddDbContextCheck<GameBoxDbContext>("database");
        return services;
    }
}
