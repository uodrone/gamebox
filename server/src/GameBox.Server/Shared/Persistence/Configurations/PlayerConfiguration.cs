using GameBox.Server.Features.Leaderboards.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GameBox.Server.Shared.Persistence.Configurations;

public sealed class PlayerConfiguration : IEntityTypeConfiguration<Player>
{
    public void Configure(EntityTypeBuilder<Player> builder)
    {
        builder.HasKey(p => p.PlayerId);
        builder.Property(p => p.PlayerId).HasMaxLength(128);
        builder.Property(p => p.Nick).HasMaxLength(64).IsRequired();
    }
}
