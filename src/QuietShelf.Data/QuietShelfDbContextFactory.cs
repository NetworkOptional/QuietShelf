using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace QuietShelf.Data;

public sealed class QuietShelfDbContextFactory : IDesignTimeDbContextFactory<QuietShelfDbContext>
{
    public QuietShelfDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<QuietShelfDbContext>();
        optionsBuilder.UseSqlite("Data Source=quietshelf-design.db");
        return new QuietShelfDbContext(optionsBuilder.Options);
    }
}
