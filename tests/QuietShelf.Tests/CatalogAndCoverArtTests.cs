using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using QuietShelf.Core.Entities;
using QuietShelf.Core.Enums;
using QuietShelf.Core.Models;
using QuietShelf.Data;
using QuietShelf.Services.Catalog;
using QuietShelf.Services.Media;
using SkiaSharp;

namespace QuietShelf.Tests;

public sealed class CatalogAndCoverArtTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(
        Path.GetTempPath(),
        $"quietshelf-p2-{Guid.NewGuid():N}");

    private StoragePaths CreatePaths()
    {
        Directory.CreateDirectory(_tempRoot);
        StoragePaths paths = StoragePaths.CreateDefault(_tempRoot);
        paths.EnsureDirectoriesExist();
        return paths;
    }

    private static TestDbContextFactory CreateFactory(string dbPath)
    {
        DbContextOptions<QuietShelfDbContext> options = new DbContextOptionsBuilder<QuietShelfDbContext>()
            .UseSqlite($"Data Source={dbPath}")
            .Options;
        return new TestDbContextFactory(options);
    }

    [Fact]
    public async Task CreateEditMultiCopyBatchAndDeleteLifecycleWorks()
    {
        StoragePaths paths = CreatePaths();
        TestDbContextFactory factory = CreateFactory(paths.DatabasePath);
        await using (QuietShelfDbContext initDb = factory.CreateDbContext())
        {
            var initializer = new DatabaseInitializer(initDb);
            await initializer.InitializeAsync();
        }

        var service = new CatalogService(factory);

        int firstCopyId = await service.CreateGameWithCopyAsync(
            new GameTitle
            {
                Title = "Signal Echo",
                Platform = GamePlatform.PS5,
                Edition = "Standard",
                Barcode = "045496590420",
                OfflinePlayable = PreservationStatus.Yes,
                DownloadOrPatchRequired = PreservationStatus.No,
                AccountRequired = PreservationStatus.No,
                FormatIntegrity = "Full disc build"
            },
            new PhysicalCopy
            {
                OwnershipStatus = OwnershipStatus.Owned,
                CopyPurpose = "Play Copy",
                MediaRevision = "v1.00",
                Condition = CopyCondition.Mint,
                PlayStatus = PlayStatus.Playing,
                PricePaidCents = 5999
            },
            ["Sci-Fi", "Single-Player"]);

        CatalogRow? firstRow = await service.GetRowByCopyIdAsync(firstCopyId);
        Assert.NotNull(firstRow);
        Assert.Equal("Signal Echo", firstRow.Title);
        Assert.Equal("$59.99", firstRow.PriceText);
        Assert.Contains("Sci-Fi", firstRow.Tags);

        // Duplicate detection by barcode
        IReadOnlyList<DuplicateMatch> barcodeDupes = await service.FindPotentialDuplicatesAsync(
            "045496590420",
            "Different Name",
            GamePlatform.PS5);
        Assert.Single(barcodeDupes);
        Assert.Contains("Barcode", barcodeDupes[0].MatchReason, StringComparison.OrdinalIgnoreCase);

        // Duplicate detection by title + platform
        IReadOnlyList<DuplicateMatch> titleDupes = await service.FindPotentialDuplicatesAsync(
            null,
            "signal echo",
            GamePlatform.PS5);
        Assert.Single(titleDupes);
        Assert.Contains("Title", titleDupes[0].MatchReason, StringComparison.OrdinalIgnoreCase);

        // Add a second physical copy (Sealed reprint) to the same title
        int secondCopyId = await service.AddCopyToExistingTitleAsync(
            firstRow.GameTitleId,
            new PhysicalCopy
            {
                OwnershipStatus = OwnershipStatus.Owned,
                CopyPurpose = "Sealed Copy",
                MediaRevision = "v1.02 reprint",
                Condition = CopyCondition.Sealed,
                PlayStatus = PlayStatus.Unplayed,
                PricePaidCents = 6999
            },
            ["Sealed"]);

        IReadOnlyList<CatalogRow> rows = await service.GetAllRowsAsync();
        Assert.Equal(2, rows.Count);
        Assert.All(rows, r => Assert.Equal(firstRow.GameTitleId, r.GameTitleId));

        // Batch edit both copies
        int updated = await service.BatchUpdateCopiesAsync(
            [firstCopyId, secondCopyId],
            new BatchCopyUpdate
            {
                OfflinePlayable = PreservationStatus.Yes,
                DoesItPlayChecked = true,
                AddTagName = "Preserved",
                RemoveTagName = "Single-Player"
            });
        Assert.Equal(2, updated);

        rows = await service.GetAllRowsAsync();
        Assert.All(rows, r =>
        {
            Assert.True(r.DoesItPlayChecked);
            Assert.Contains("Preserved", r.Tags);
            Assert.DoesNotContain("Single-Player", r.Tags);
        });

        // Update first copy and title
        await service.UpdateTitleAndCopyAsync(
            new GameTitle
            {
                Id = firstRow.GameTitleId,
                Title = "Signal Echo Director Cut",
                Platform = GamePlatform.PS5,
                Edition = "Deluxe",
                Barcode = "045496590420",
                OfflinePlayable = PreservationStatus.Yes,
                DownloadOrPatchRequired = PreservationStatus.No,
                AccountRequired = PreservationStatus.No
            },
            new PhysicalCopy
            {
                Id = firstCopyId,
                GameTitleId = firstRow.GameTitleId,
                OwnershipStatus = OwnershipStatus.Owned,
                CopyPurpose = "Play Copy",
                Condition = CopyCondition.Good,
                PlayStatus = PlayStatus.Completed,
                PricePaidCents = 5999
            },
            ["Completed"]);

        CatalogRow? edited = await service.GetRowByCopyIdAsync(firstCopyId);
        Assert.NotNull(edited);
        Assert.Equal("Signal Echo Director Cut", edited.Title);
        Assert.Equal(PlayStatus.Completed, edited.PlayStatus);
        Assert.Single(edited.Tags, "Completed");

        // Deleting one copy keeps the shared title and the remaining copy
        await service.DeleteCopyAsync(firstCopyId);
        rows = await service.GetAllRowsAsync();
        Assert.Single(rows);
        Assert.Equal(secondCopyId, rows[0].CopyId);

        // Deleting the final copy removes the title as well
        await service.DeleteCopyAsync(secondCopyId);
        rows = await service.GetAllRowsAsync();
        Assert.Empty(rows);
    }

    [Fact]
    public async Task CoverArtServiceSanitizesResizesAndBlocksTraversal()
    {
        StoragePaths paths = CreatePaths();
        var coverService = new CoverArtService(paths);

        // Create a tall 600x1200 image to verify downscaling to <= 900px height
        string sourcePath = Path.Combine(_tempRoot, "source-cover.png");
        using (var bitmap = new SKBitmap(600, 1200))
        {
            bitmap.Erase(SKColors.SteelBlue);
            using SKImage image = SKImage.FromBitmap(bitmap);
            using SKData data = image.Encode(SKEncodedImageFormat.Png, 90);
            await File.WriteAllBytesAsync(sourcePath, data.ToArray());
        }

        string storedFileName = await coverService.ImportCoverArtAsync(sourcePath);
        string? resolved = coverService.ResolveCoverArtPath(storedFileName);
        Assert.NotNull(resolved);
        Assert.True(File.Exists(resolved));

        using (SKBitmap savedBitmap = SKBitmap.Decode(resolved))
        {
            Assert.NotNull(savedBitmap);
            Assert.Equal(900, savedBitmap.Height);
            Assert.Equal(450, savedBitmap.Width);
        }

        // Reject path traversal
        Assert.Null(coverService.ResolveCoverArtPath("../settings.json"));
        Assert.Null(coverService.ResolveCoverArtPath("/etc/passwd"));

        // Reject corrupted non-image file
        string invalidFile = Path.Combine(_tempRoot, "corrupt.png");
        await File.WriteAllTextAsync(invalidFile, "not an image");
        await Assert.ThrowsAsync<InvalidDataException>(() => coverService.ImportCoverArtAsync(invalidFile));

        // Respect referenced flag on delete
        coverService.DeleteCoverArtIfUnused(storedFileName, isStillReferenced: true);
        Assert.True(File.Exists(resolved));

        coverService.DeleteCoverArtIfUnused(storedFileName, isStillReferenced: false);
        Assert.False(File.Exists(resolved));
    }

    [Theory]
    [InlineData("", true, null)]
    [InlineData("59.99", true, 5999)]
    [InlineData("$12.50", true, 1250)]
    [InlineData("0", true, 0)]
    [InlineData("-5.00", false, null)]
    [InlineData("abc", false, null)]
    public void PriceParsingUsesIntegerCentsSafely(string input, bool expectedOk, int? expectedCents)
    {
        bool ok = CatalogDisplay.TryParsePriceToCents(input, out int? cents);
        Assert.Equal(expectedOk, ok);
        Assert.Equal(expectedCents, cents);
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try
        {
            if (Directory.Exists(_tempRoot))
            {
                Directory.Delete(_tempRoot, recursive: true);
            }
        }
        catch (IOException)
        {
            // Ignore cleanup lock contention on temp directory.
        }
    }

    private sealed class TestDbContextFactory(DbContextOptions<QuietShelfDbContext> options)
        : IDbContextFactory<QuietShelfDbContext>
    {
        public QuietShelfDbContext CreateDbContext() => new(options);
    }
}
