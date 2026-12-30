using System.IO.Compression;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using QuietShelf.Core.Entities;
using QuietShelf.Core.Enums;
using QuietShelf.Data;

namespace QuietShelf.Tests;

public sealed class DatabaseAndBackupTests : IDisposable
{
    private readonly string _tempDir;

    public DatabaseAndBackupTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"quietshelf-db-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    [Fact]
    public async Task InitializeAsync_MigratesAndSupportsMultipleCopiesWithTags()
    {
        StoragePaths paths = StoragePaths.CreateDefault(_tempDir);
        paths.EnsureDirectoriesExist();

        await using QuietShelfDbContext db = CreateDbContext(paths.DatabasePath);
        var initializer = new DatabaseInitializer(db);
        await initializer.InitializeAsync();

        AppSettings? settings = await db.AppSettings.SingleOrDefaultAsync();
        Assert.NotNull(settings);
        Assert.False(settings.AllowNetworkLookups);

        var sealedTag = new Tag { Name = "Sealed Collection" };
        var playTag = new Tag { Name = "Weekend Play" };

        var title = new GameTitle
        {
            Title = "Sample Adventure Quest",
            Platform = GamePlatform.Switch,
            Edition = "Standard",
            Barcode = "045496590420",
            OfflinePlayable = PreservationStatus.Yes,
            DownloadOrPatchRequired = PreservationStatus.No,
            AccountRequired = PreservationStatus.No,
            Copies =
            [
                new PhysicalCopy
                {
                    CopyPurpose = "Play Copy",
                    Condition = CopyCondition.Good,
                    MediaRevision = "rev-000",
                    PricePaidCents = 5999,
                    PlayStatus = PlayStatus.Beaten,
                    Tags = [playTag]
                },
                new PhysicalCopy
                {
                    CopyPurpose = "Sealed Copy",
                    Condition = CopyCondition.Sealed,
                    MediaRevision = "rev-002",
                    PricePaidCents = 5999,
                    PlayStatus = PlayStatus.Unplayed,
                    Tags = [sealedTag]
                }
            ]
        };

        db.GameTitles.Add(title);
        await db.SaveChangesAsync();

        GameTitle loaded = await db.GameTitles
            .Include(g => g.Copies)
            .ThenInclude(c => c.Tags)
            .SingleAsync();

        Assert.Equal("Sample Adventure Quest", loaded.Title);
        Assert.Equal(2, loaded.Copies.Count);
        Assert.Contains(loaded.Copies, c => c.CopyPurpose == "Play Copy" && c.Tags.Any(t => t.Name == "Weekend Play"));
        Assert.Contains(loaded.Copies, c => c.CopyPurpose == "Sealed Copy" && c.Tags.Any(t => t.Name == "Sealed Collection"));
    }

    [Fact]
    public async Task InitializeAsync_RefusesDatabaseNewerThanSupportedSchema()
    {
        StoragePaths paths = StoragePaths.CreateDefault(_tempDir);
        paths.EnsureDirectoriesExist();

        await using (var conn = new SqliteConnection($"Data Source={paths.DatabasePath}"))
        {
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = $"PRAGMA user_version = {QuietShelfDbContext.CurrentSchemaVersion + 1};";
            await cmd.ExecuteNonQueryAsync();
        }

        await using QuietShelfDbContext db = CreateDbContext(paths.DatabasePath);
        var initializer = new DatabaseInitializer(db);

        DatabaseSchemaTooNewException ex = await Assert.ThrowsAsync<DatabaseSchemaTooNewException>(
            () => initializer.InitializeAsync());

        Assert.Equal(QuietShelfDbContext.CurrentSchemaVersion + 1, ex.DatabaseVersion);
        Assert.Equal(QuietShelfDbContext.CurrentSchemaVersion, ex.SupportedVersion);
    }

    [Fact]
    public async Task BackupAndRestore_RoundTripsDatabaseAndCoverArt()
    {
        StoragePaths paths = StoragePaths.CreateDefault(_tempDir);
        paths.EnsureDirectoriesExist();

        await using (QuietShelfDbContext db = CreateDbContext(paths.DatabasePath))
        {
            await new DatabaseInitializer(db).InitializeAsync();
            db.GameTitles.Add(new GameTitle
            {
                Title = "Orbital Test Run",
                Platform = GamePlatform.PS5,
                CoverArtFileName = "orbital.png",
                Copies = [new PhysicalCopy { CopyPurpose = "Play Copy" }]
            });
            await db.SaveChangesAsync();
        }

        string coverPath = Path.Combine(paths.CoverArtDirectory, "orbital.png");
        byte[] originalCoverBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        await File.WriteAllBytesAsync(coverPath, originalCoverBytes);

        var backupService = new SqliteBackupService(paths, "0.1.0");
        string backupZip = Path.Combine(_tempDir, "test-backup.qsbackup");
        await backupService.CreateBackupAsync(backupZip);

        // Mutate live state after backup
        await using (QuietShelfDbContext db = CreateDbContext(paths.DatabasePath))
        {
            db.GameTitles.RemoveRange(db.GameTitles);
            await db.SaveChangesAsync();
        }

        File.Delete(coverPath);

        // Restore and verify
        await backupService.RestoreBackupAsync(backupZip);

        await using (QuietShelfDbContext db = CreateDbContext(paths.DatabasePath))
        {
            GameTitle restored = await db.GameTitles.Include(g => g.Copies).SingleAsync();
            Assert.Equal("Orbital Test Run", restored.Title);
            Assert.Single(restored.Copies);
        }

        Assert.True(File.Exists(coverPath));
        Assert.Equal(originalCoverBytes, await File.ReadAllBytesAsync(coverPath));
    }

    [Fact]
    public async Task RestoreBackupAsync_TamperedDatabase_ThrowsBackupIntegrityException()
    {
        StoragePaths paths = StoragePaths.CreateDefault(_tempDir);
        paths.EnsureDirectoriesExist();

        await using (QuietShelfDbContext db = CreateDbContext(paths.DatabasePath))
        {
            await new DatabaseInitializer(db).InitializeAsync();
        }

        var backupService = new SqliteBackupService(paths, "0.1.0");
        string backupZip = Path.Combine(_tempDir, "tampered.qsbackup");
        await backupService.CreateBackupAsync(backupZip);

        // Tamper with the database entry inside the zip
        using (var archive = ZipFile.Open(backupZip, ZipArchiveMode.Update))
        {
            ZipArchiveEntry? entry = archive.GetEntry("quietshelf.db");
            Assert.NotNull(entry);
            await using Stream stream = entry.Open();
            stream.WriteByte(0xFF);
        }

        await Assert.ThrowsAsync<BackupIntegrityException>(() => backupService.RestoreBackupAsync(backupZip));
    }

    private static QuietShelfDbContext CreateDbContext(string dbPath)
    {
        var options = new DbContextOptionsBuilder<QuietShelfDbContext>()
            .UseSqlite($"Data Source={dbPath}")
            .Options;
        return new QuietShelfDbContext(options);
    }
}
