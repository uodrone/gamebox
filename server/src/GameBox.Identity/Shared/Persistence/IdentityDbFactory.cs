using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace GameBox.Identity.Shared.Persistence;

/// <summary>Контекст для инструментов EF (dotnet ef migrations add …): подключение к базе не требуется.</summary>
public sealed class IdentityDbFactory : IDesignTimeDbContextFactory<IdentityDb>
{
    public IdentityDb CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<IdentityDb>()
            .UseNpgsql("Host=localhost;Database=identity_design")
            .UseSnakeCaseNamingConvention()
            .UseOpenIddict()
            .Options);
}
