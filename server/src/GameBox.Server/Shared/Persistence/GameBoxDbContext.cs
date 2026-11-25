using GameBox.Server.Features.NickScores.Entities;
using GameBox.Server.Features.Leaderboards.Entities;
using GameBox.Server.Features.Matches.Entities;
using GameBox.Server.Features.Results.Entities;
using Microsoft.EntityFrameworkCore;

namespace GameBox.Server.Shared.Persistence;

/// <summary>База GameBoxServer (ТЗ 11). Связь с Identity — только по player_id; объединений между базами нет.</summary>
public sealed class GameBoxDbContext(DbContextOptions<GameBoxDbContext> options) : DbContext(options), IUnitOfWork
{
    public DbSet<Player> Players => Set<Player>();

    public DbSet<ErasedPlayer> ErasedPlayers => Set<ErasedPlayer>();

    public DbSet<LeaderboardEntry> LeaderboardEntries => Set<LeaderboardEntry>();

    public DbSet<InputLog> InputLogs => Set<InputLog>();

    public DbSet<Match> Matches => Set<Match>();

    public DbSet<MatchPlayer> MatchPlayers => Set<MatchPlayer>();

    public DbSet<NickScore> NickScores => Set<NickScore>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(GameBoxDbContext).Assembly);
}
