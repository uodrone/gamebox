using GameBox.Server.Features.Leaderboards.Entities;
using GameBox.Server.Features.Matches.Entities;
using GameBox.Server.Features.Results.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GameBox.Server.Shared.Persistence.Configurations;

public sealed class LeaderboardEntryConfiguration : IEntityTypeConfiguration<LeaderboardEntry>
{
    public void Configure(EntityTypeBuilder<LeaderboardEntry> builder)
    {
        builder.HasKey(e => new { e.Game, e.Mode, e.Season, e.PlayerId });
        builder.Property(e => e.Game).HasMaxLength(32);
        builder.Property(e => e.Mode).HasMaxLength(32);
        builder.Property(e => e.Season).HasMaxLength(32);
        builder.Property(e => e.PlayerId).HasMaxLength(128);
        builder.HasOne<Player>().WithMany().HasForeignKey(e => e.PlayerId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<InputLog>().WithMany().HasForeignKey(e => e.LogId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<Match>().WithMany().HasForeignKey(e => e.MatchId).OnDelete(DeleteBehavior.SetNull);
        // порядок таблицы: значение по убыванию, затем кто раньше
        builder.HasIndex(e => new { e.Game, e.Mode, e.Season, e.Value, e.AchievedAt })
            .IsDescending(false, false, false, true, false)
            .HasDatabaseName("ix_leaderboard_rank");
    }
}
