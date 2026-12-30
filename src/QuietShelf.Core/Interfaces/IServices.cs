using QuietShelf.Core.Entities;
using QuietShelf.Core.Enums;
using QuietShelf.Core.Models;
using QuietShelf.Core.Updates;

namespace QuietShelf.Core.Interfaces;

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

public interface IBackupService
{
    Task<string> CreateBackupAsync(string destinationZipPath, CancellationToken cancellationToken = default);

    Task<string> CreateAutomaticBackupAsync(string reasonSlug, CancellationToken cancellationToken = default);

    Task RestoreBackupAsync(string backupZipPath, CancellationToken cancellationToken = default);
}

public interface IUpdateCheckerService
{
    UpdateState GetCurrentState();

    UpdateFile LoadSettings();

    void SaveConsentAndInterval(bool? consent, int intervalMinutes);

    Task<UpdateState> CheckNowAsync(CancellationToken cancellationToken = default);
}

public interface IPreservationLookupProvider
{
    string ProviderName { get; }

    Task<PreservationLookupResult?> LookupAsync(
        string title,
        GamePlatform platform,
        CancellationToken cancellationToken = default);
}

public interface IGameMetadataProvider
{
    string ProviderName { get; }

    Task<GameMetadataLookupResult?> LookupByBarcodeOrTitleAsync(
        string? barcode,
        string? title,
        GamePlatform? platform,
        CancellationToken cancellationToken = default);
}

public interface IBarcodeDecoder
{
    Task<string?> DecodeFromImageAsync(string imagePath, CancellationToken cancellationToken = default);
}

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

    Task<IReadOnlyList<string>> GetAllTagNamesAsync(CancellationToken cancellationToken = default);
}

public interface ICoverArtService
{
    Task<string> ImportCoverArtAsync(string sourceImagePath, CancellationToken cancellationToken = default);

    Task<string> ImportCoverArtBytesAsync(byte[] rawBytes, CancellationToken cancellationToken = default);

    string? ResolveCoverArtPath(string? fileName);

    void DeleteCoverArtIfUnused(string? fileName, bool isStillReferenced);
}

public interface ICatalogTransferService
{
    Task ExportCsvAsync(IReadOnlyList<CatalogRow> rows, string destinationPath, CancellationToken cancellationToken = default);

    Task ExportJsonAsync(IReadOnlyList<CatalogRow> rows, string destinationPath, CancellationToken cancellationToken = default);

    Task ExportXlsxAsync(IReadOnlyList<CatalogRow> rows, string destinationPath, CancellationToken cancellationToken = default);

    Task<CatalogImportSummary> ImportCsvAsync(string sourcePath, CancellationToken cancellationToken = default);

    Task<CatalogImportSummary> ImportJsonAsync(string sourcePath, CancellationToken cancellationToken = default);

    Task<CatalogImportSummary> ImportXlsxAsync(string sourcePath, CancellationToken cancellationToken = default);
}

public interface ICatalogPdfService
{
    Task GenerateCatalogReportAsync(
        IReadOnlyList<CatalogRow> rows,
        string destinationPdfPath,
        string reportTitle = "QuietShelf Physical Game Preservation Report",
        CancellationToken cancellationToken = default);
}
