using GameBox.Server.Features.Results.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GameBox.Server.Shared.Persistence.Configurations;

public sealed class InputLogConfiguration : IEntityTypeConfiguration<InputLog>
{
    public void Configure(EntityTypeBuilder<InputLog> builder)
    {
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).ValueGeneratedNever();
        builder.Property(l => l.Game).HasMaxLength(32);
        builder.Property(l => l.Mode).HasMaxLength(32);
        builder.Property(l => l.PlayerId).HasMaxLength(128);
        builder.Property(l => l.Log).IsRequired();
        builder.HasIndex(l => new { l.PlayerId, l.CreatedAt });
    }
}
