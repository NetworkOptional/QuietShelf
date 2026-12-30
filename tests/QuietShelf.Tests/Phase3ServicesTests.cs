using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using QuietShelf.Core.Entities;
using QuietShelf.Core.Enums;
using QuietShelf.Core.Interfaces;
using QuietShelf.Core.Models;
using QuietShelf.Data;
using QuietShelf.Services.Barcode;
using QuietShelf.Services.Catalog;
using QuietShelf.Services.Lookups;
using QuietShelf.Services.Network;
using QuietShelf.Services.Printing;
using QuietShelf.Services.Transfer;
using SkiaSharp;
using ZXing;
using ZXing.Common;

namespace QuietShelf.Tests;

public sealed class Phase3ServicesTests : IDisposable
{
    private readonly string _tempRoot = Path.Combine(
        Path.GetTempPath(),
        $"quietshelf-p3-{Guid.NewGuid():N}");

    [Fact]
    public async Task BarcodeImageDecoderReadsGeneratedEan13Png()
    {
        Directory.CreateDirectory(_tempRoot);
        string barcodePath = Path.Combine(_tempRoot, "barcode-test.png");
        const string expectedEan13 = "0045496590420";

        var writer = new BarcodeWriterGeneric
        {
            Format = BarcodeFormat.EAN_13,
            Options = new EncodingOptions
            {
                Width = 420,
                Height = 160,
                Margin = 16
            }
        };

        BitMatrix matrix = writer.Encode(expectedEan13);
        using (var bitmap = new SKBitmap(matrix.Width, matrix.Height))
        {
            for (int y = 0; y < matrix.Height; y++)
            {
                for (int x = 0; x < matrix.Width; x++)
                {
                    bitmap.SetPixel(x, y, matrix[x, y] ? SKColors.Black : SKColors.White);
                }
            }

            using SKImage image = SKImage.FromBitmap(bitmap);
            using SKData data = image.Encode(SKEncodedImageFormat.Png, 100);
            await File.WriteAllBytesAsync(barcodePath, data.ToArray());
        }

        var decoder = new BarcodeImageDecoder();
        string? decoded = await decoder.DecodeFromImageAsync(barcodePath);
        Assert.Equal("045496590420", decoded);
    }

    [Fact]
    public async Task TransferServiceExportsAndImportsCsvJsonAndXlsxWithFormulaSafety()
    {
        Directory.CreateDirectory(_tempRoot);
        StoragePaths paths = StoragePaths.CreateDefault(_tempRoot);
        paths.EnsureDirectoriesExist();

        var factory = new TestDbContextFactory(
            new DbContextOptionsBuilder<QuietShelfDbContext>()
                .UseSqlite($"Data Source={paths.DatabasePath}")
                .Options);

        await using (QuietShelfDbContext initDb = factory.CreateDbContext())
        {
            var initializer = new DatabaseInitializer(initDb);
            await initializer.InitializeAsync();
        }

        var catalog = new CatalogService(factory);
        await catalog.CreateGameWithCopyAsync(
            new GameTitle
            {
                Title = "Iron Harbor",
                Platform = GamePlatform.Switch,
                Edition = "Standard",
                Barcode = "045496590420",
                OfflinePlayable = PreservationStatus.Yes,
                DownloadOrPatchRequired = PreservationStatus.No,
                AccountRequired = PreservationStatus.No,
                PreservationNotes = "=HYPERLINK(\"http://example.com\")"
            },
            new PhysicalCopy
            {
                OwnershipStatus = OwnershipStatus.Owned,
                CopyPurpose = "Play Copy",
                Condition = CopyCondition.Mint,
                PlayStatus = PlayStatus.Beaten,
                PricePaidCents = 4999
            },
            ["Action", "Preserved"]);

        IReadOnlyList<CatalogRow> sourceRows = await catalog.GetAllRowsAsync();
        var transfer = new CatalogTransferService(catalog);

        string csvPath = Path.Combine(_tempRoot, "export.csv");
        string jsonPath = Path.Combine(_tempRoot, "export.json");
        string xlsxPath = Path.Combine(_tempRoot, "export.xlsx");

        await transfer.ExportCsvAsync(sourceRows, csvPath);
        await transfer.ExportJsonAsync(sourceRows, jsonPath);
        await transfer.ExportXlsxAsync(sourceRows, xlsxPath);

        string csvText = await File.ReadAllTextAsync(csvPath);
        Assert.Contains("'=HYPERLINK", csvText, StringComparison.Ordinal);

        // Import into a fresh database for each format
        CatalogImportSummary csvSummary = await ImportIntoFreshDbAsync(csvPath, (svc, p) => svc.ImportCsvAsync(p));
        Assert.Equal(1, csvSummary.ImportedCount);
        Assert.Equal(0, csvSummary.SkippedCount);

        CatalogImportSummary jsonSummary = await ImportIntoFreshDbAsync(jsonPath, (svc, p) => svc.ImportJsonAsync(p));
        Assert.Equal(1, jsonSummary.ImportedCount);

        CatalogImportSummary xlsxSummary = await ImportIntoFreshDbAsync(xlsxPath, (svc, p) => svc.ImportXlsxAsync(p));
        Assert.Equal(1, xlsxSummary.ImportedCount);
    }

    [Fact]
    public async Task CatalogPdfServiceGeneratesValidPdfHeader()
    {
        Directory.CreateDirectory(_tempRoot);
        string pdfPath = Path.Combine(_tempRoot, "catalog-report.pdf");

        var rows = new List<CatalogRow>
        {
            new(
                CopyId: 1,
                GameTitleId: 1,
                Title: "Signal Echo",
                Platform: GamePlatform.PS5,
                Edition: "Standard",
                RegionRating: "ESRB",
                Barcode: "045496590420",
                ReleaseDate: null,
                Description: null,
                CoverArtFileName: null,
                PlayerCount: "1",
                SinglePlayer: PreservationStatus.Yes,
                MultiplayerMode: MultiplayerMode.None,
                OnlineOnly: PreservationStatus.No,
                OfflinePlayable: PreservationStatus.Yes,
                DownloadOrPatchRequired: PreservationStatus.No,
                AccountRequired: PreservationStatus.No,
                FormatIntegrity: "Full disc",
                DlcVoucherStatus: null,
                TrophyAchievementNotes: null,
                BackwardCompatibilityNotes: null,
                PreservationNotes: null,
                DataSource: DataSourceType.Manual,
                DoesItPlayChecked: true,
                LastVerifiedDate: null,
                OwnershipStatus: OwnershipStatus.Owned,
                CopyPurpose: "Play Copy",
                MediaRevision: "v1.00",
                HasMedia: true,
                HasCase: true,
                HasCoverArt: true,
                HasManual: false,
                HasInserts: false,
                Condition: CopyCondition.Mint,
                PurchaseDate: null,
                PurchaseStore: null,
                PricePaidCents: 5999,
                PurchaseNotes: null,
                PlayStatus: PlayStatus.Completed,
                CopyNotes: null,
                Tags: ["Preserved"])
        };

        var pdfService = new CatalogPdfService();
        await pdfService.GenerateCatalogReportAsync(rows, pdfPath);

        Assert.True(File.Exists(pdfPath));
        byte[] bytes = await File.ReadAllBytesAsync(pdfPath);
        Assert.True(bytes.Length > 200);
        Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5), StringComparison.Ordinal);
    }

    [Fact]
    public async Task LookupProvidersBlockOutboundRequestsWhenNetworkIsOff()
    {
        using var client = new HttpClient();
        var gate = new NetworkConsentGate(client);
        Assert.False(gate.IsGlobalNetworkEnabled);

        var doesItPlay = new DoesItPlayLookupProvider(gate);
        var wikidata = new WikidataMetadataProvider(gate);

        await Assert.ThrowsAsync<NetworkBlockedException>(() =>
            doesItPlay.LookupAsync("Signal Echo", GamePlatform.PS5));

        await Assert.ThrowsAsync<NetworkBlockedException>(() =>
            wikidata.LookupByBarcodeOrTitleAsync("045496590420", "Signal Echo", GamePlatform.PS5));
    }

    [Fact]
    public void LookupResponseParsersHandleUpcDoesItPlayAndWikidata()
    {
        const string upcJson = """
            {
              "code": "OK",
              "items": [
                {
                  "title": "Cuphead Standard Edition - PlayStation 4",
                  "description": "Find PS4 CUPHEAD by alliance entertainment."
                }
              ]
            }
            """;

        GameMetadataLookupResult? upcResult = WikidataMetadataProvider.ParseUpcItemDbResponse(upcJson, "811949035479");
        Assert.NotNull(upcResult);
        Assert.Equal("Cuphead", upcResult.Title);
        Assert.Equal(GamePlatform.PS4, upcResult.Platform);
        Assert.Equal("Standard Edition", upcResult.Edition);

        const string dipSearchJson = """
            [
              {
                "title": "Cuphead",
                "platform": "Switch",
                "platformCode": "switch",
                "url": "game/Cuphead/switch/Switch%20OLED"
              },
              {
                "title": "Cuphead",
                "platform": "PS4",
                "platformCode": "ps4",
                "url": "game/Cuphead/ps4/PS5%20BC?region=ESRB&version=Standard"
              }
            ]
            """;

        string? bestUrl = DoesItPlayLookupProvider.FindBestGameUrl(dipSearchJson, "Cuphead", "ps4");
        Assert.Equal("game/Cuphead/ps4/PS5%20BC?region=ESRB&version=Standard", bestUrl);

        const string dipHtml = """
            <div class="playoffline resultGroup">
              <div class="description"><b>Offline play:</b></div>
              <div class="result yes">Yes</div>
            </div>
            <div class="requiredownload resultGroup">
              <div class="description"><b>Download required:</b></div>
              <div class="result no">No</div>
            </div>
            <div class="doesitplay-comments">
              <b>Comments:</b>
              <p>No issues found.<br />The Delicious Last Course DLC included on disc.<br />All trophies earned unlocked properly.<br />Version 1.05 on disc.<br />Number of players: 1-2 (Single Player, Co-Op).</p>
            </div>
            """;

        var hit = new DoesItPlayLookupProvider.SearchHit(
            "game/Cuphead/ps4/PS5%20BC",
            "ESRB",
            "PS5 BC",
            "co62ao",
            new DateOnly(2023, 4, 19));

        PreservationLookupResult? dipResult = DoesItPlayLookupProvider.ParseDetailHtml(
            dipHtml,
            new Uri("https://www.doesitplay.org/game/Cuphead/ps4/PS5%20BC"),
            hit);
        Assert.NotNull(dipResult);
        Assert.Equal(PreservationStatus.Yes, dipResult.OfflinePlayable);
        Assert.Equal(PreservationStatus.No, dipResult.DownloadOrPatchRequired);
        Assert.Equal("ESRB", dipResult.RegionRating);
        Assert.Equal("1-2", dipResult.PlayerCount);
        Assert.Equal(MultiplayerMode.Local, dipResult.MultiplayerMode);
        Assert.Equal("Version 1.05 on disc", dipResult.MediaRevision);
        Assert.Contains("Delicious Last Course DLC", dipResult.DlcVoucherStatus, StringComparison.Ordinal);
        Assert.Contains("trophies", dipResult.TrophyAchievementNotes, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("PS5 BC", dipResult.BackwardCompatibilityNotes, StringComparison.Ordinal);
        Assert.Equal(new DateOnly(2023, 4, 19), dipResult.LastVerifiedDate);
        Assert.Equal(new Uri("https://images.igdb.com/igdb/image/upload/t_cover_big/co62ao.jpg"), dipResult.CoverImageUrl);

        const string wikidataJson = """
            {
              "search": [
                {
                  "id": "Q123456",
                  "label": "Signal Echo",
                  "description": "2025 action adventure video game"
                }
              ]
            }
            """;

        GameMetadataLookupResult? wdResult = WikidataMetadataProvider.ParseResponse(wikidataJson);
        Assert.NotNull(wdResult);
        Assert.Equal("Signal Echo", wdResult.Title);
        Assert.Equal("2025 action adventure video game", wdResult.Description);
        Assert.Equal(new Uri("https://www.wikidata.org/wiki/Q123456"), wdResult.SourceUrl);
    }

    private async Task<CatalogImportSummary> ImportIntoFreshDbAsync(
        string filePath,
        Func<CatalogTransferService, string, Task<CatalogImportSummary>> importAction)
    {
        string subDir = Path.Combine(_tempRoot, Guid.NewGuid().ToString("N"));
        StoragePaths paths = StoragePaths.CreateDefault(subDir);
        paths.EnsureDirectoriesExist();

        var factory = new TestDbContextFactory(
            new DbContextOptionsBuilder<QuietShelfDbContext>()
                .UseSqlite($"Data Source={paths.DatabasePath}")
                .Options);

        await using (QuietShelfDbContext db = factory.CreateDbContext())
        {
            await new DatabaseInitializer(db).InitializeAsync();
        }

        var catalog = new CatalogService(factory);
        var transfer = new CatalogTransferService(catalog);
        return await importAction(transfer, filePath);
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
            // Ignore temp cleanup lock contention.
        }
    }

    private sealed class TestDbContextFactory(DbContextOptions<QuietShelfDbContext> options)
        : IDbContextFactory<QuietShelfDbContext>
    {
        public QuietShelfDbContext CreateDbContext() => new(options);
    }
}
