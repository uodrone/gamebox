using GameBox.Server.Features.NickScores.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace GameBox.Server.Shared.Persistence.Configurations;

public sealed class NickScoreConfiguration : IEntityTypeConfiguration<NickScore>
{
    public void Configure(EntityTypeBuilder<NickScore> builder)
    {
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Game).HasMaxLength(32);
        builder.Property(e => e.Season).HasMaxLength(32);
        builder.Property(e => e.NickKey).HasMaxLength(64);
        builder.Property(e => e.Nick).HasMaxLength(64);
        builder.Property(e => e.OwnerId).HasMaxLength(128);
        // один рекорд на ник в игре и сезоне; гонку двух первых результатов одного ника решает этот индекс (409)
        builder.HasIndex(e => new { e.Game, e.Season, e.NickKey }).IsUnique().HasDatabaseName("ux_nick_scores_nick");
        // порядок таблицы: значение по убыванию, затем кто раньше
        builder.HasIndex(e => new { e.Game, e.Season, e.Hidden, e.Value, e.AchievedAt })
            .IsDescending(false, false, false, true, false)
            .HasDatabaseName("ix_nick_scores_rank");
    }
}
