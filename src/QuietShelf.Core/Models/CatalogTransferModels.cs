using QuietShelf.Core.Enums;

namespace QuietShelf.Core.Models;

public sealed record CatalogImportSummary(
    int ImportedCount,
    int SkippedCount,
    IReadOnlyList<string> Warnings);

/// <summary>
/// Flat serialization DTO used for CSV, JSON and Excel (.xlsx) catalog import and export.
/// </summary>
public sealed class CatalogTransferRecord
{
    public string Title { get; set; } = string.Empty;

    public string Platform { get; set; } = nameof(GamePlatform.PS5);

    public string Edition { get; set; } = "Standard";

    public string? RegionRating { get; set; }

    public string? Barcode { get; set; }

    public string? ReleaseDate { get; set; }

    public string? Description { get; set; }

    public string? PlayerCount { get; set; }

    public string SinglePlayer { get; set; } = nameof(PreservationStatus.Unknown);

    public string MultiplayerMode { get; set; } = nameof(Enums.MultiplayerMode.Unknown);

    public string OnlineOnly { get; set; } = nameof(PreservationStatus.Unknown);

    public string OfflinePlayable { get; set; } = nameof(PreservationStatus.Unknown);

    public string DownloadOrPatchRequired { get; set; } = nameof(PreservationStatus.Unknown);

    public string AccountRequired { get; set; } = nameof(PreservationStatus.Unknown);

    public string? FormatIntegrity { get; set; }

    public string? DlcVoucherStatus { get; set; }

    public string? TrophyAchievementNotes { get; set; }

    public string? BackwardCompatibilityNotes { get; set; }

    public string? PreservationNotes { get; set; }

    public bool DoesItPlayChecked { get; set; }

    public string? LastVerifiedDate { get; set; }

    public string OwnershipStatus { get; set; } = nameof(Enums.OwnershipStatus.Owned);

    public string CopyPurpose { get; set; } = "Play Copy";

    public string? MediaRevision { get; set; }

    public bool HasMedia { get; set; } = true;

    public bool HasCase { get; set; } = true;

    public bool HasCoverArt { get; set; } = true;

    public bool HasManual { get; set; }

    public bool HasInserts { get; set; }

    public string Condition { get; set; } = nameof(CopyCondition.Good);

    public string? PurchaseDate { get; set; }

    public string? PurchaseStore { get; set; }

    public int? PricePaidCents { get; set; }

    public string PlayStatus { get; set; } = nameof(Enums.PlayStatus.Unplayed);

    public string? CopyNotes { get; set; }

    public string? Tags { get; set; }
}
