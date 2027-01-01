using QuietShelf.Core.Entities;
using QuietShelf.Core.Enums;
using QuietShelf.Core.Models;
using QuietShelf.Core.Updates;

namespace QuietShelf.Core.Interfaces;

/// <summary>
/// Identifies which optional online feature is requesting outbound HTTPS access through <see cref="INetworkConsentGate"/>.
/// </summary>
public enum NetworkFeatureScope
{
    UpdateCheck = 1,
    DoesItPlayLookup = 2,
    MetadataLookup = 3
}

public sealed record NetworkRequestContext(
    NetworkFeatureScope Scope,
    Uri TargetUri,
    string Purpose);

public sealed record BackupManifest(
    string AppVersion,
    int SchemaVersion,
    DateTimeOffset CreatedUtc,
    string DatabaseFileName,
    string DatabaseSha256,
    IReadOnlyDictionary<string, string> CoverArtChecksums);

public sealed record PreservationLookupResult(
    string SourceName,
    PreservationStatus OfflinePlayable,
    PreservationStatus DownloadOrPatchRequired,
    PreservationStatus AccountRequired,
    string? Notes,
    Uri? SourceUrl,
    string? RegionRating = null,
    string? PlayerCount = null,
    MultiplayerMode? MultiplayerMode = null,
    string? MediaRevision = null,
    string? DlcVoucherStatus = null,
    string? TrophyAchievementNotes = null,
    string? BackwardCompatibilityNotes = null,
    DateOnly? LastVerifiedDate = null,
    Uri? CoverImageUrl = null);

public sealed record GameMetadataLookupResult(
    string SourceName,
    string? Title,
    string? Description,
    DateOnly? ReleaseDate,
    string? PlayerCount,
    Uri? SourceUrl,
    GamePlatform? Platform = null,
    string? Edition = null,
    Uri? CoverImageUrl = null);

/// <summary>
/// Central security boundary that blocks all outbound HTTP requests unless the user explicitly enables network access,
/// enforces HTTPS-only URLs and prevents silent background traffic.
/// </summary>
public interface INetworkConsentGate
{
    bool IsGlobalNetworkEnabled { get; }

    void SetGlobalNetworkEnabled(bool enabled);

    bool IsScopeAllowed(NetworkFeatureScope scope);

    void SetScopeAllowed(NetworkFeatureScope scope, bool allowed);

    Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        NetworkRequestContext context,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Creates and restores verified .qsbackup ZIP archives containing a WAL-safe SQLite snapshot, cover art and SHA-256 manifest.
/// </summary>
public interface IBackupService
{
    Task<string> CreateBackupAsync(string destinationZipPath, CancellationToken cancellationToken = default);

    Task<string> CreateAutomaticBackupAsync(string reasonSlug, CancellationToken cancellationToken = default);

    Task RestoreBackupAsync(string backupZipPath, CancellationToken cancellationToken = default);
}

/// <summary>
/// Inform-only release checker that queries public GitHub releases behind <see cref="INetworkConsentGate"/>
/// without ever downloading or installing updates.
/// </summary>
public interface IUpdateCheckerService
{
    UpdateState GetCurrentState();

    UpdateFile LoadSettings();

    void SaveConsentAndInterval(bool? consent, int intervalMinutes);

    Task<UpdateState> CheckNowAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Queries community physical media preservation databases (DoesItPlay.org) behind <see cref="INetworkConsentGate"/>.
/// </summary>
public interface IPreservationLookupProvider
{
    string ProviderName { get; }

    Task<PreservationLookupResult?> LookupAsync(
        string title,
        GamePlatform platform,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Resolves retail barcode and title metadata (UPCitemdb, Wikipedia and Wikidata) behind <see cref="INetworkConsentGate"/>.
/// </summary>
public interface IGameMetadataProvider
{
    string ProviderName { get; }

    Task<GameMetadataLookupResult?> LookupByBarcodeOrTitleAsync(
        string? barcode,
        string? title,
        GamePlatform? platform,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Decodes retail UPC/EAN barcodes from a temporary local image file without storing the photo.
/// </summary>
public interface IBarcodeDecoder
{
    Task<string?> DecodeFromImageAsync(string imagePath, CancellationToken cancellationToken = default);
}

public sealed record CatalogClearResult(
    int DeletedCopies,
    int DeletedTitles,
    IReadOnlyList<string> OrphanedCoverArtFiles);

/// <summary>
/// Provides normalized CRUD, multi-copy management, duplicate detection, tag assignment and batch updates over SQLite.
/// </summary>
public interface ICatalogService
{
    Task<IReadOnlyList<CatalogRow>> GetAllRowsAsync(CancellationToken cancellationToken = default);

    Task<CatalogRow?> GetRowByCopyIdAsync(int copyId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DuplicateMatch>> FindPotentialDuplicatesAsync(
        string? barcode,
        string? title,
        GamePlatform platform,
        int? excludeTitleId = null,
        CancellationToken cancellationToken = default);

    Task<int> CreateGameWithCopyAsync(
        GameTitle title,
        PhysicalCopy copy,
        IEnumerable<string> tagNames,
        CancellationToken cancellationToken = default);

    Task<int> AddCopyToExistingTitleAsync(
        int gameTitleId,
        PhysicalCopy copy,
        IEnumerable<string> tagNames,
        CancellationToken cancellationToken = default);

    Task UpdateTitleAndCopyAsync(
        GameTitle updatedTitle,
        PhysicalCopy updatedCopy,
        IEnumerable<string> tagNames,
        CancellationToken cancellationToken = default);

    Task<int> BatchUpdateCopiesAsync(
        IReadOnlyList<int> copyIds,
        BatchCopyUpdate update,
        CancellationToken cancellationToken = default);

    Task DeleteCopyAsync(int copyId, CancellationToken cancellationToken = default);

    Task<CatalogClearResult> ClearCatalogAsync(
        CatalogClearScope scope,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>> GetAllTagNamesAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Validates, resizes and re-encodes cover art locally as sanitized PNG files with path-traversal protection.
/// </summary>
public interface ICoverArtService
{
    Task<string> ImportCoverArtAsync(string sourceImagePath, CancellationToken cancellationToken = default);

    Task<string> ImportCoverArtBytesAsync(byte[] rawBytes, CancellationToken cancellationToken = default);

    string? ResolveCoverArtPath(string? fileName);

    void DeleteCoverArtIfUnused(string? fileName, bool isStillReferenced);
}

/// <summary>
/// Handles CSV, JSON and Excel (.xlsx) catalog export and import with spreadsheet formula-injection sanitization.
/// </summary>
public interface ICatalogTransferService
{
    Task ExportCsvAsync(IReadOnlyList<CatalogRow> rows, string destinationPath, CancellationToken cancellationToken = default);

    Task ExportJsonAsync(IReadOnlyList<CatalogRow> rows, string destinationPath, CancellationToken cancellationToken = default);

    Task ExportXlsxAsync(IReadOnlyList<CatalogRow> rows, string destinationPath, CancellationToken cancellationToken = default);

    Task<CatalogImportSummary> ImportCsvAsync(string sourcePath, CancellationToken cancellationToken = default);

    Task<CatalogImportSummary> ImportJsonAsync(string sourcePath, CancellationToken cancellationToken = default);

    Task<CatalogImportSummary> ImportXlsxAsync(string sourcePath, CancellationToken cancellationToken = default);
}

/// <summary>
/// Generates printable landscape PDF preservation reports directly from the filtered catalog using SkiaSharp.
/// </summary>
public interface ICatalogPdfService
{
    Task GenerateCatalogReportAsync(
        IReadOnlyList<CatalogRow> rows,
        string destinationPdfPath,
        string reportTitle = "QuietShelf Physical Game Preservation Report",
        CancellationToken cancellationToken = default);
}
