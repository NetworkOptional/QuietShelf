using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using QuietShelf.Core.Entities;
using QuietShelf.Core.Interfaces;

namespace QuietShelf.Data;

public sealed class DatabaseSchemaTooNewException(int databaseVersion, int supportedVersion)
    : InvalidOperationException(
        $"This database uses schema version {databaseVersion}, which is newer than this version of QuietShelf supports ({supportedVersion}). Upgrade QuietShelf before opening it.")
{
    public int DatabaseVersion { get; } = databaseVersion;

    public int SupportedVersion { get; } = supportedVersion;
}

/// <summary>
/// Applies pending EF Core migrations, enables SQLite WAL mode and foreign keys, guards against opening
/// databases from newer schema versions and seeds default offline AppSettings.
/// </summary>
public sealed class DatabaseInitializer(
    QuietShelfDbContext dbContext,
    IBackupService? backupService = null)
{
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        var connection = (SqliteConnection)dbContext.Database.GetDbConnection();
        bool existedBefore = !string.IsNullOrEmpty(connection.DataSource) &&
                             connection.DataSource != ":memory:" &&
                             File.Exists(connection.DataSource) &&
                             new FileInfo(connection.DataSource).Length > 0;

        await connection.OpenAsync(cancellationToken);

        int existingSchemaVersion = await ReadUserVersionAsync(connection, cancellationToken);
        if (existingSchemaVersion > QuietShelfDbContext.CurrentSchemaVersion)
        {
            throw new DatabaseSchemaTooNewException(existingSchemaVersion, QuietShelfDbContext.CurrentSchemaVersion);
        }

        if (existedBefore && backupService is not null)
        {
            var pending = await dbContext.Database.GetPendingMigrationsAsync(cancellationToken);
            if (pending.Any())
            {
                await backupService.CreateAutomaticBackupAsync("pre-migration", cancellationToken);
            }
        }

        await ExecutePragmaAsync(connection, "PRAGMA journal_mode=WAL;", cancellationToken);
        await ExecutePragmaAsync(connection, "PRAGMA foreign_keys=ON;", cancellationToken);

        await dbContext.Database.MigrateAsync(cancellationToken);

        await ExecutePragmaAsync(
            connection,
            $"PRAGMA user_version={QuietShelfDbContext.CurrentSchemaVersion};",
            cancellationToken);

        if (!await dbContext.AppSettings.AnyAsync(cancellationToken))
        {
            dbContext.AppSettings.Add(new AppSettings
            {
                Id = 1,
                AllowNetworkLookups = false,
                AllowDoesItPlayLookup = false,
                AllowMetadataLookup = false,
                PromptBeforeEveryNetworkRequest = true,
                WarnOnDuplicateBarcode = true
            });
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    public static async Task<int> ReadUserVersionAsync(SqliteConnection connection, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(connection);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "PRAGMA user_version;";
        object? scalar = await cmd.ExecuteScalarAsync(cancellationToken);
        return scalar is long value ? checked((int)value) : 0;
    }

    private static async Task ExecutePragmaAsync(SqliteConnection connection, string sql, CancellationToken cancellationToken)
    {
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }
}
