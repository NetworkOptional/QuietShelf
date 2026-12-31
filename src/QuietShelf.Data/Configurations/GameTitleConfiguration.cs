using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuietShelf.Core.Entities;

namespace QuietShelf.Data.Configurations;

/// <summary>
/// EF Core Fluent API mapping and indexes for GameTitle and its one-to-many PhysicalCopy relationship.
/// </summary>
public sealed class GameTitleConfiguration : IEntityTypeConfiguration<GameTitle>
{
    public void Configure(EntityTypeBuilder<GameTitle> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("GameTitles");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Title)
            .IsRequired()
            .HasMaxLength(300)
            .UseCollation("NOCASE");

        builder.Property(x => x.Edition)
            .IsRequired()
            .HasMaxLength(120);

        builder.Property(x => x.RegionRating).HasMaxLength(80);
        builder.Property(x => x.Barcode).HasMaxLength(32);
        builder.Property(x => x.Description).HasMaxLength(4000);
        builder.Property(x => x.CoverArtFileName).HasMaxLength(260);
        builder.Property(x => x.PlayerCount).HasMaxLength(80);
        builder.Property(x => x.FormatIntegrity).HasMaxLength(500);
        builder.Property(x => x.DlcVoucherStatus).HasMaxLength(500);
        builder.Property(x => x.TrophyAchievementNotes).HasMaxLength(1000);
        builder.Property(x => x.BackwardCompatibilityNotes).HasMaxLength(1000);
        builder.Property(x => x.PreservationNotes).HasMaxLength(4000);

        builder.HasIndex(x => x.Title);
        builder.HasIndex(x => x.Platform);
        builder.HasIndex(x => new { x.Title, x.Platform });
        builder.HasIndex(x => x.Barcode);

        builder.HasMany(x => x.Copies)
            .WithOne(x => x.GameTitle)
            .HasForeignKey(x => x.GameTitleId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
