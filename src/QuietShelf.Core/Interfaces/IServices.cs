using QuietShelf.Core.Enums;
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
    Uri? SourceUrl);

public sealed record GameMetadataLookupResult(
    string SourceName,
    string? Title,
    string? Description,
    DateOnly? ReleaseDate,
    string? PlayerCount,
    Uri? SourceUrl);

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
