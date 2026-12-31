using Microsoft.EntityFrameworkCore;
using QuietShelf.Core.Entities;

namespace QuietShelf.Data;

/// <summary>
/// Entity Framework Core DbContext mapping the normalized GameTitle -> PhysicalCopy -> Tag SQLite schema
/// using Fluent API configurations (the same patterns used with SQL Server).
/// </summary>
public sealed class QuietShelfDbContext(DbContextOptions<QuietShelfDbContext> options) : DbContext(options)
{
    public const int CurrentSchemaVersion = 1;

    public DbSet<GameTitle> GameTitles => Set<GameTitle>();

    public DbSet<PhysicalCopy> PhysicalCopies => Set<PhysicalCopy>();

    public DbSet<Tag> Tags => Set<Tag>();

    public DbSet<AppSettings> AppSettings => Set<AppSettings>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(QuietShelfDbContext).Assembly);
    }
}
