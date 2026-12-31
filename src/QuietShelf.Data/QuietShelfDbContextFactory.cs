using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace QuietShelf.Data;

/// <summary>
/// Design-time EF Core factory used by dotnet-ef CLI commands to generate and inspect SQLite migrations.
/// </summary>
public sealed class QuietShelfDbContextFactory : IDesignTimeDbContextFactory<QuietShelfDbContext>
{
    public QuietShelfDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<QuietShelfDbContext>();
        optionsBuilder.UseSqlite("Data Source=quietshelf-design.db");
        return new QuietShelfDbContext(optionsBuilder.Options);
    }
}
