using GameBox.Server.Features.Matches.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GameBox.Server.Shared.Persistence.Configurations;

public sealed class MatchConfiguration : IEntityTypeConfiguration<Match>
{
    public void Configure(EntityTypeBuilder<Match> builder)
    {
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.Game).HasMaxLength(32);
        builder.Property(m => m.Mode).HasMaxLength(32);
        builder.Property(m => m.RoomCode).HasMaxLength(16);
        builder.Property(m => m.GameVersion).HasMaxLength(32);
        builder.HasMany(m => m.Players).WithOne().HasForeignKey(p => p.MatchId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(m => new { m.Game, m.Mode, m.FinishedAt });
    }
}
