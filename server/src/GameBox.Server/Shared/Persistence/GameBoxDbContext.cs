using GameBox.Server.Features.NickScores.Entities;
using GameBox.Server.Features.Matches.Entities;
using Microsoft.EntityFrameworkCore;

namespace GameBox.Server.Shared.Persistence;

/// <summary>База GameBoxServer (ТЗ 11). Standalone-режим: только история матчей и рекорды по нику.</summary>
public sealed class GameBoxDbContext(DbContextOptions<GameBoxDbContext> options) : DbContext(options), IUnitOfWork
{
    public DbSet<Match> Matches => Set<Match>();

    public DbSet<MatchPlayer> MatchPlayers => Set<MatchPlayer>();

    public DbSet<NickScore> NickScores => Set<NickScore>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(GameBoxDbContext).Assembly);
}
