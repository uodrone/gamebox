using GameBox.Server.Features.Matches.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GameBox.Server.Shared.Persistence.Configurations;

public sealed class MatchPlayerConfiguration : IEntityTypeConfiguration<MatchPlayer>
{
    public void Configure(EntityTypeBuilder<MatchPlayer> builder)
    {
        builder.HasKey(p => new { p.MatchId, p.Seat });
        builder.Property(p => p.PlayerId).HasMaxLength(128);
        builder.Property(p => p.Nick).HasMaxLength(64);
        builder.HasIndex(p => p.PlayerId);
    }
}
