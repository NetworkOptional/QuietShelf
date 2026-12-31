using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using QuietShelf.Core.Entities;

namespace QuietShelf.Data.Configurations;

/// <summary>
/// EF Core Fluent API mapping for the singleton AppSettings table.
/// </summary>
public sealed class AppSettingsConfiguration : IEntityTypeConfiguration<AppSettings>
{
    public void Configure(EntityTypeBuilder<AppSettings> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.ToTable("AppSettings");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.RowDensity)
            .IsRequired()
            .HasMaxLength(32);

        builder.Property(x => x.VisibleColumnsJson).HasMaxLength(4000);
    }
}
