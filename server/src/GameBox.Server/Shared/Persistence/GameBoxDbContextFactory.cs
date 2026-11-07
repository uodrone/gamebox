using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace GameBox.Server.Shared.Persistence;

/// <summary>Контекст для инструментов EF (dotnet ef migrations add …): подключение к базе не требуется.</summary>
public sealed class GameBoxDbContextFactory : IDesignTimeDbContextFactory<GameBoxDbContext>
{
    public GameBoxDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<GameBoxDbContext>()
            .UseNpgsql("Host=localhost;Database=gamebox_design")
            .UseSnakeCaseNamingConvention()
            .Options);
}
