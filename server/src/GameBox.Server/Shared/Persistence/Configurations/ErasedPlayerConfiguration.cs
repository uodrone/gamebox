using GameBox.Server.Features.Leaderboards.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GameBox.Server.Shared.Persistence.Configurations;

public sealed class ErasedPlayerConfiguration : IEntityTypeConfiguration<ErasedPlayer>
{
    public void Configure(EntityTypeBuilder<ErasedPlayer> builder)
    {
        builder.HasKey(p => p.PlayerId);
        builder.Property(p => p.PlayerId).HasMaxLength(128);
    }
}
