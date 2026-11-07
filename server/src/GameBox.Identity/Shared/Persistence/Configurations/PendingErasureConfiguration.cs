using GameBox.Identity.Features.Erasure.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GameBox.Identity.Shared.Persistence.Configurations;

public sealed class PendingErasureConfiguration : IEntityTypeConfiguration<PendingErasure>
{
    public void Configure(EntityTypeBuilder<PendingErasure> builder)
    {
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.PlayerId).HasMaxLength(450).IsRequired();
        builder.Property(e => e.LastError).HasMaxLength(500);
        // выборка «что пора доставить»
        builder.HasIndex(e => new { e.DeliveredAt, e.NextAttemptAt });
    }
}
