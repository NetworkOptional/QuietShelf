using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using QuietShelf.App.Theming;
using QuietShelf.App.ViewModels;
using QuietShelf.Core.Entities;
using QuietShelf.Core.Enums;
using QuietShelf.Core.Interfaces;
using QuietShelf.Core.Models;
using QuietShelf.Data;
using QuietShelf.Services.Barcode;
using QuietShelf.Services.Catalog;
using QuietShelf.Services.Lookups;
using QuietShelf.Services.Media;
using QuietShelf.Services.Network;
using QuietShelf.Services.Printing;
using QuietShelf.Services.Transfer;
using QuietShelf.Services.Updates;
using SkiaSharp;

namespace QuietShelf.Tests;

public sealed class SecurityAndFeatureTests
{
    [Fact]
    public async Task SqlInjectionPayloadsAreTreatedAsLiteralText()
    {
        using TempDirScope temp = new();
        StoragePaths paths = StoragePaths.CreateDefault(temp.Path);
        TestDbFactory factory = await CreateInitializedFactoryAsync(paths);
        CatalogService catalog = new(factory);

        const string maliciousTitle = "Cuphead'; DROP TABLE GameTitles; --";
        const string maliciousNotes = "' OR 1=1; DELETE FROM PhysicalCopies; --";
        const string maliciousTag = "'; DROP TABLE Tags; --";

        int copyId = await catalog.CreateGameWithCopyAsync(
            new GameTitle
            {
                Title = maliciousTitle,
                Platform = GamePlatform.PS4,
                Edition = "Standard",
                OfflinePlayable = PreservationStatus.Yes,
                DownloadOrPatchRequired = PreservationStatus.No,
                AccountRequired = PreservationStatus.No,
                PreservationNotes = maliciousNotes
            },
            new PhysicalCopy
            {
                OwnershipStatus = OwnershipStatus.Owned,
                CopyPurpose = "Play Copy",
                Condition = CopyCondition.Good,
                PlayStatus = PlayStatus.Unplayed
            },
            [maliciousTag]);

        IReadOnlyList<CatalogRow> rows = await catalog.GetAllRowsAsync();
        Assert.Single(rows);
        Assert.Equal(copyId, rows[0].CopyId);
        Assert.Equal(maliciousTitle, rows[0].Title);
        Assert.Equal(maliciousNotes, rows[0].PreservationNotes);
        Assert.Contains(maliciousTag, rows[0].Tags);
    }

    [Theory]
    [InlineData("=CMD|' /C calc'!A0")]
    [InlineData("+1+1")]
    [InlineData("-2+3")]
    [InlineData("@SUM(A1:A2)")]
    [InlineData("\t=HYPERLINK(\"https://example.com\")")]
    [InlineData("\r=1+1")]
    [InlineData("  =2+2")]
    public void SpreadsheetFormulaEscapeNeutralizesDangerousPrefixes(string payload)
    {
        string? escaped = CatalogTransferService.EscapeFormula(payload);
        Assert.NotNull(escaped);
        Assert.StartsWith("'", escaped, StringComparison.Ordinal);
    }

    [Fact]
    public async Task BackupRestoreBlocksZipSlipPathTraversalInManifest()
    {
        using TempDirScope temp = new();
        StoragePaths paths = StoragePaths.CreateDefault(temp.Path);
        _ = await CreateInitializedFactoryAsync(paths);
        SqliteBackupService backupService = new(paths, "0.1.0");

        string maliciousZip = Path.Combine(temp.Path, "evil.qsbackup");
        byte[] fakeCover = Encoding.UTF8.GetBytes("evil");
        string coverHash = Convert.ToHexStringLower(SHA256.HashData(fakeCover));
        SqliteConnection.ClearAllPools();
        byte[] realDbBytes = await File.ReadAllBytesAsync(paths.DatabasePath);
        string realDbHash = Convert.ToHexStringLower(SHA256.HashData(realDbBytes));

        using (ZipArchive archive = ZipFile.Open(maliciousZip, ZipArchiveMode.Create))
        {
            ZipArchiveEntry dbEntry = archive.CreateEntry("quietshelf.db");
            await using (Stream s = dbEntry.Open())
            {
                await s.WriteAsync(realDbBytes);
            }

            ZipArchiveEntry evilEntry = archive.CreateEntry("covers/../evil.png");
            await using (Stream s = evilEntry.Open())
            {
                await s.WriteAsync(fakeCover);
            }

            BackupManifest manifest = new(
                AppVersion: "0.1.0",
                SchemaVersion: QuietShelfDbContext.CurrentSchemaVersion,
                CreatedUtc: DateTimeOffset.UtcNow,
                DatabaseFileName: "quietshelf.db",
                DatabaseSha256: realDbHash,
                CoverArtChecksums: new Dictionary<string, string>
                {
                    ["../evil.png"] = coverHash
                });

            ZipArchiveEntry manifestEntry = archive.CreateEntry("manifest.json");
            await using Stream ms = manifestEntry.Open();
            await JsonSerializer.SerializeAsync(ms, manifest);
        }

        await Assert.ThrowsAsync<BackupIntegrityException>(() => backupService.RestoreBackupAsync(maliciousZip));
        Assert.False(File.Exists(Path.Combine(temp.Path, "evil.png")));
    }

    [Theory]
    [InlineData("http://example.com/api")]
    [InlineData("file:///etc/passwd")]
    [InlineData("ftp://example.com/file")]
    public async Task NetworkConsentGateRejectsNonHttpsSchemesEvenWhenEnabled(string uri)
    {
        using HttpClient client = new(new StubHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)));
        NetworkConsentGate gate = new(client, NullLogger<NetworkConsentGate>.Instance);
        gate.SetGlobalNetworkEnabled(true);
        gate.SetScopeAllowed(NetworkFeatureScope.MetadataLookup, true);

        using HttpRequestMessage req = new(HttpMethod.Get, uri);
        await Assert.ThrowsAsync<NetworkBlockedException>(() =>
            gate.SendAsync(req, new NetworkRequestContext(NetworkFeatureScope.MetadataLookup, new Uri(uri), "Test")));
    }

    [Fact]
    public async Task CoverArtImportBytesSanitizesValidPngAndRejectsScriptBytes()
    {
        using TempDirScope temp = new();
        StoragePaths paths = StoragePaths.CreateDefault(temp.Path);
        CoverArtService service = new(paths);

        byte[] forged = Encoding.UTF8.GetBytes("<script>alert('xss')</script>");
        await Assert.ThrowsAsync<InvalidDataException>(() => service.ImportCoverArtBytesAsync(forged));

        using SKBitmap bmp = new(16, 16);
        using SKCanvas canvas = new(bmp);
        canvas.Clear(SKColors.CornflowerBlue);
        using SKImage img = SKImage.FromBitmap(bmp);
        using SKData pngData = img.Encode(SKEncodedImageFormat.Png, 90);

        string fileName = await service.ImportCoverArtBytesAsync(pngData.ToArray());
        Assert.EndsWith(".png", fileName, StringComparison.OrdinalIgnoreCase);
        Assert.True(File.Exists(service.ResolveCoverArtPath(fileName)));
    }

    [Fact]
    public async Task OnlineLookupProvidersAndReviewViewModelMapFieldsAndPreserveUserEdits()
    {
        using HttpClient client = new(new StubHttpHandler(req =>
        {
            string url = req.RequestUri!.AbsoluteUri;
            if (url.Contains("api.upcitemdb.com", StringComparison.OrdinalIgnoreCase))
            {
                const string upcJson = """
                    {"code":"OK","items":[{"title":"Cuphead Standard Edition - PlayStation 4","description":"Retail PS4 copy","images":["https://cdn.example.com/retail-cuphead.jpg"]}]}
                    """;
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(upcJson, Encoding.UTF8, "application/json")
                };
            }

            if (url.Contains("en.wikipedia.org/api/rest_v1/page/summary", StringComparison.OrdinalIgnoreCase))
            {
                const string wikiJson = """
                    {"title":"Cuphead","extract":"Cuphead is a 2017 run and gun video game developed by Studio MDHR."}
                    """;
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(wikiJson, Encoding.UTF8, "application/json")
                };
            }

            if (url.Contains("doesitplay.org/search?q=", StringComparison.OrdinalIgnoreCase))
            {
                const string searchJson = """
                    [{"title":"Cuphead","platform":"PS4","platformCode":"ps4","url":"game/Cuphead/ps4/PS5%20BC"}]
                    """;
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(searchJson, Encoding.UTF8, "application/json")
                };
            }

            const string detailHtml = """
                <html><head><meta property="og:image" content="https://www.doesitplay.org/covers/generic-cuphead.jpg" /></head>
                <body>
                <div class="playoffline resultGroup"><div class="description"><b>Offline play:</b></div><div class="result yes">Yes</div></div>
                <div class="requiredownload resultGroup"><div class="description"><b>Download required:</b></div><div class="result no">No</div></div>
                <div class="doesitplay-comments"><b>Comments:</b><p>No issues found.<br />Version 1.05 on disc.<br />The Delicious Last Course DLC included on disc.<br />All trophies earned unlocked properly.</p></div>
                </body></html>
                """;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(detailHtml, Encoding.UTF8, "text/html")
            };
        }));

        NetworkConsentGate gate = new(client, NullLogger<NetworkConsentGate>.Instance);
        gate.SetGlobalNetworkEnabled(true);
        gate.SetScopeAllowed(NetworkFeatureScope.MetadataLookup, true);
        gate.SetScopeAllowed(NetworkFeatureScope.DoesItPlayLookup, true);

        WikidataMetadataProvider metadataProvider = new(gate);
        DoesItPlayLookupProvider dipProvider = new(gate);

        GameMetadataLookupResult? meta = await metadataProvider.LookupByBarcodeOrTitleAsync("811949035479", string.Empty, null);
        Assert.NotNull(meta);
        Assert.Equal("Cuphead", meta.Title);
        Assert.Equal(GamePlatform.PS4, meta.Platform);
        Assert.Equal("https://cdn.example.com/retail-cuphead.jpg", meta.CoverImageUrl?.AbsoluteUri);
        Assert.Contains("Studio MDHR", meta.Description, StringComparison.Ordinal);

        PreservationLookupResult? dip = await dipProvider.LookupAsync("Cuphead", GamePlatform.PS4);
        Assert.NotNull(dip);
        Assert.Equal(PreservationStatus.Yes, dip.OfflinePlayable);
        Assert.Equal(PreservationStatus.No, dip.DownloadOrPatchRequired);
        Assert.Equal("Version 1.05 on disc", dip.MediaRevision);

        using TempDirScope temp = new();
        StoragePaths paths = StoragePaths.CreateDefault(temp.Path);
        TestDbFactory factory = await CreateInitializedFactoryAsync(paths);
        CatalogService catalog = new(factory);
        GameEditorViewModel editor = new(catalog, GameEditorMode.AddNew, null)
        {
            Title = "My Custom User Title"
        };

        LookupReviewViewModel review = new("Cuphead", dip, meta, editor);
        LookupFieldProposal titleProposal = review.Proposals.First(p => p.FieldKey == "Title");
        Assert.False(titleProposal.ApplyField);

        LookupFieldProposal coverProposal = review.Proposals.First(p => p.FieldKey == "CoverArtImage");
        Assert.Equal("https://cdn.example.com/retail-cuphead.jpg", review.ProposedCoverImageUrl?.AbsoluteUri);
        Assert.True(coverProposal.ApplyField);
    }

    [Fact]
    public void ThemePaletteManagerRoundTripsAllEightThemes()
    {
        foreach (string themeName in ThemePaletteManager.ThemeNames)
        {
            AppThemeMode mode = ThemePaletteManager.ParseThemeMode(themeName);
            string roundTripped = ThemePaletteManager.ToDisplayName(mode);
            Assert.Equal(themeName, roundTripped);
        }
    }

    [Fact]
    public async Task UiPreferencesAndColumnWidthsPersistInSqlite()
    {
        using TempDirScope temp = new();
        StoragePaths paths = StoragePaths.CreateDefault(temp.Path);
        TestDbFactory factory = await CreateInitializedFactoryAsync(paths);

        await using (QuietShelfDbContext db = factory.CreateDbContext())
        {
            AppSettings settings = await db.AppSettings.FirstAsync(x => x.Id == 1);
            settings.Theme = AppThemeMode.ArcadeMidnight;
            settings.RowDensity = "Comfortable";
            settings.AllowNetworkLookups = true;
            settings.VisibleColumnsJson = JsonSerializer.Serialize(new
            {
                fontSize = "Text: Large",
                columnWidths = new Dictionary<string, double> { ["Title"] = 275.5 }
            });
            await db.SaveChangesAsync();
        }

        using HttpClient client = new(new StubHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)));
        NetworkConsentGate gate = new(client, NullLogger<NetworkConsentGate>.Instance);
        CatalogService catalog = new(factory);
        CoverArtService coverArt = new(paths);
        SqliteBackupService backup = new(paths, "0.1.0");
        UpdateCheckerService updater = new(Path.Combine(temp.Path, "update-state.json"), "0.1.0", gate);
        BarcodeImageDecoder decoder = new();
        CatalogTransferService transfer = new(catalog);
        CatalogPdfService pdf = new();
        DoesItPlayLookupProvider dip = new(gate);
        WikidataMetadataProvider meta = new(gate);

        MainWindowViewModel vm = new(
            "0.1.0", catalog, coverArt, backup, gate, updater, decoder, transfer, pdf, dip, meta, factory);

        await vm.LoadUiPreferencesAsync();
        Assert.Equal("Arcade Midnight", vm.SelectedTheme);
        Assert.Equal("Comfortable", vm.SelectedRowDensity);
        Assert.Equal("Text: Large", vm.SelectedFontSize);
        Assert.True(vm.AllowNetworkLookups);
        Assert.Equal(275.5, vm.SavedColumnWidths["Title"]);

        vm.ResetColumnWidths();
        Assert.Empty(vm.SavedColumnWidths);
    }

    private static async Task<TestDbFactory> CreateInitializedFactoryAsync(StoragePaths paths)
    {
        DbContextOptions<QuietShelfDbContext> options = new DbContextOptionsBuilder<QuietShelfDbContext>()
            .UseSqlite($"Data Source={paths.DatabasePath}")
            .Options;

        await using (QuietShelfDbContext db = new(options))
        {
            DatabaseInitializer initializer = new(db);
            await initializer.InitializeAsync();
        }

        return new TestDbFactory(options);
    }

    private sealed class TestDbFactory(DbContextOptions<QuietShelfDbContext> options) : IDbContextFactory<QuietShelfDbContext>
    {
        public QuietShelfDbContext CreateDbContext() => new(options);
    }

    private sealed class StubHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(responder(request));
    }

    [Fact]
    public async Task DemoCatalog36Barcodes_ImportsAll36GamesCleanly()
    {
        using TempDirScope temp = new();
        StoragePaths paths = StoragePaths.CreateDefault(temp.Path);
        TestDbFactory factory = await CreateInitializedFactoryAsync(paths);
        CatalogService catalog = new(factory);
        CatalogTransferService transfer = new(catalog);

        string samplePath = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "..",
            "samples", "demo-catalog-36-barcodes.json"));
        Assert.True(File.Exists(samplePath), $"Sample catalog not found at {samplePath}");

        CatalogImportSummary summary = await transfer.ImportJsonAsync(samplePath);
        Assert.Equal(36, summary.ImportedCount);
        Assert.Equal(0, summary.SkippedCount);

        IReadOnlyList<CatalogRow> rows = await catalog.GetAllRowsAsync();
        Assert.Equal(36, rows.Count);
        Assert.Contains(rows, r => r.Barcode == "810136673364" && r.Platform == GamePlatform.Switch2);
        Assert.Contains(rows, r => r.Barcode == "883929838318" && r.FormatIntegrity == "Game-Key Card");
    }

    [Fact]
    public async Task ClearCatalogByScope_RemovesOnlyMatchingPlatformsCleansOrphansAndPreservesSettings()
    {
        using TempDirScope temp = new();
        StoragePaths paths = StoragePaths.CreateDefault(temp.Path);
        TestDbFactory factory = await CreateInitializedFactoryAsync(paths);
        CatalogService catalog = new(factory);

        await using (QuietShelfDbContext db = factory.CreateDbContext())
        {
            AppSettings settings = await db.AppSettings.SingleAsync();
            settings.Theme = AppThemeMode.ArcadeMidnight;
            await db.SaveChangesAsync();
        }

        await catalog.CreateGameWithCopyAsync(
            new GameTitle { Title = "Super Mario Bros. Wonder", Platform = GamePlatform.Switch, CoverArtFileName = "mario.png" },
            new PhysicalCopy { CopyPurpose = "Play Copy" },
            ["NintendoOnly", "SharedTag"]);

        await catalog.CreateGameWithCopyAsync(
            new GameTitle { Title = "Cyberpunk 2077", Platform = GamePlatform.Switch2, CoverArtFileName = "cp2077.png" },
            new PhysicalCopy { CopyPurpose = "Play Copy" },
            ["NintendoOnly"]);

        await catalog.CreateGameWithCopyAsync(
            new GameTitle { Title = "Ghost of Tsushima", Platform = GamePlatform.PS4, CoverArtFileName = "ghost.png" },
            new PhysicalCopy { CopyPurpose = "Play Copy" },
            ["PSOnly", "SharedTag"]);

        await catalog.CreateGameWithCopyAsync(
            new GameTitle { Title = "Demon's Souls", Platform = GamePlatform.PS5, CoverArtFileName = "demons.png" },
            new PhysicalCopy { CopyPurpose = "Play Copy" },
            ["PSOnly"]);

        await catalog.CreateGameWithCopyAsync(
            new GameTitle { Title = "Hitman 2", Platform = GamePlatform.XboxOne, CoverArtFileName = "hitman.png" },
            new PhysicalCopy { CopyPurpose = "Play Copy" },
            ["XboxOnly"]);

        await catalog.CreateGameWithCopyAsync(
            new GameTitle { Title = "Armored Core VI", Platform = GamePlatform.XboxSeriesXS, CoverArtFileName = "ac6.png" },
            new PhysicalCopy { CopyPurpose = "Play Copy" },
            ["XboxOnly"]);

        CatalogClearResult nintendoClear = await catalog.ClearCatalogAsync(CatalogClearScope.Nintendo);
        Assert.Equal(2, nintendoClear.DeletedCopies);
        Assert.Equal(2, nintendoClear.DeletedTitles);
        Assert.Contains("mario.png", nintendoClear.OrphanedCoverArtFiles);
        Assert.Contains("cp2077.png", nintendoClear.OrphanedCoverArtFiles);

        IReadOnlyList<CatalogRow> afterNintendo = await catalog.GetAllRowsAsync();
        Assert.Equal(4, afterNintendo.Count);
        Assert.DoesNotContain(afterNintendo, r => r.Platform is GamePlatform.Switch or GamePlatform.Switch2);

        IReadOnlyList<string> tagsAfterNintendo = await catalog.GetAllTagNamesAsync();
        Assert.DoesNotContain("NintendoOnly", tagsAfterNintendo);
        Assert.Contains("SharedTag", tagsAfterNintendo);

        CatalogClearResult psClear = await catalog.ClearCatalogAsync(CatalogClearScope.PlayStation);
        Assert.Equal(2, psClear.DeletedCopies);
        Assert.Equal(2, psClear.DeletedTitles);
        Assert.Equal(2, (await catalog.GetAllRowsAsync()).Count);

        CatalogClearResult xboxClear = await catalog.ClearCatalogAsync(CatalogClearScope.Xbox);
        Assert.Equal(2, xboxClear.DeletedCopies);
        Assert.Empty(await catalog.GetAllRowsAsync());
        Assert.Empty(await catalog.GetAllTagNamesAsync());

        // Re-seed one row and verify Clear All clears everything while preserving AppSettings.
        await catalog.CreateGameWithCopyAsync(
            new GameTitle { Title = "Pikmin 4", Platform = GamePlatform.Switch },
            new PhysicalCopy { CopyPurpose = "Play Copy" },
            ["Temp"]);

        CatalogClearResult allClear = await catalog.ClearCatalogAsync(CatalogClearScope.All);
        Assert.Equal(1, allClear.DeletedCopies);
        Assert.Empty(await catalog.GetAllRowsAsync());

        await using (QuietShelfDbContext db = factory.CreateDbContext())
        {
            AppSettings settings = await db.AppSettings.SingleAsync();
            Assert.Equal(AppThemeMode.ArcadeMidnight, settings.Theme);
        }
    }

    private sealed class TempDirScope : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"qs-sec-{Guid.NewGuid():N}");

        public TempDirScope() => Directory.CreateDirectory(Path);

        public void Dispose()
        {
            SqliteConnection.ClearAllPools();
            try
            {
                if (Directory.Exists(Path))
                {
                    Directory.Delete(Path, recursive: true);
                }
            }
            catch (IOException)
            {
                // Ignore transient Windows SQLite WAL handle cleanup contention.
            }
        }
    }
}
