using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuietShelf.Core.Entities;

namespace QuietShelf.Data.Configurations;

/// <summary>
/// EF Core Fluent API mapping for PhysicalCopy and its many-to-many relationship with Tag.
/// </summary>
public sealed class PhysicalCopyConfiguration : IEntityTypeConfiguration<PhysicalCopy>
{
    public void Configure(EntityTypeBuilder<PhysicalCopy> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("PhysicalCopies");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.CopyPurpose)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(x => x.MediaRevision).HasMaxLength(120);
        builder.Property(x => x.PurchaseStore).HasMaxLength(200);
        builder.Property(x => x.PurchaseNotes).HasMaxLength(1000);
        builder.Property(x => x.CopyNotes).HasMaxLength(2000);

        builder.HasIndex(x => x.GameTitleId);
        builder.HasIndex(x => x.OwnershipStatus);
        builder.HasIndex(x => x.PlayStatus);

        builder.HasMany(x => x.Tags)
            .WithMany(x => x.Copies)
            .UsingEntity<Dictionary<string, object>>(
                "PhysicalCopyTags",
                right => right.HasOne<Tag>().WithMany().HasForeignKey("TagId").OnDelete(DeleteBehavior.Cascade),
                left => left.HasOne<PhysicalCopy>().WithMany().HasForeignKey("PhysicalCopyId").OnDelete(DeleteBehavior.Cascade),
                join =>
                {
                    join.ToTable("PhysicalCopyTags");
                    join.HasKey("PhysicalCopyId", "TagId");
                });
    }
}
