using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuietShelf.Core.Entities;

namespace QuietShelf.Data.Configurations;

/// <summary>
/// EF Core Fluent API mapping and unique name index for user-defined Tag records.
/// </summary>
public sealed class TagConfiguration : IEntityTypeConfiguration<Tag>
{
    public void Configure(EntityTypeBuilder<Tag> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("Tags");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(80)
            .UseCollation("NOCASE");

        builder.HasIndex(x => x.Name).IsUnique();
    }
}
