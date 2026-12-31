using System.Globalization;
using QuietShelf.Core.Enums;

namespace QuietShelf.Core.Models;

public static class CatalogDisplay
{
    public static string FormatPlatform(GamePlatform platform) => platform switch
    {
        GamePlatform.PS4 => "PS4",
        GamePlatform.PS5 => "PS5",
        GamePlatform.Switch => "Switch",
        GamePlatform.Switch2 => "Switch 2",
        GamePlatform.XboxOne => "Xbox One",
        GamePlatform.XboxSeriesXS => "Xbox Series X|S",
        _ => platform.ToString()
    };

    public static string FormatPreservation(PreservationStatus status) => status switch
    {
        PreservationStatus.Yes => "Yes",
        PreservationStatus.No => "No",
        PreservationStatus.Partial => "Partial",
        _ => "Unknown"
    };

    public static string FormatMultiplayer(MultiplayerMode mode) => mode switch
    {
        MultiplayerMode.None => "No",
        MultiplayerMode.Local => "Local",
        MultiplayerMode.Online => "Online",
        MultiplayerMode.LocalAndOnline => "Local + Online",
        _ => "Unknown"
    };

    public static string FormatOwnership(OwnershipStatus status) => status switch
    {
        OwnershipStatus.Owned => "Owned",
        OwnershipStatus.PreOrdered => "Pre-Ordered",
        OwnershipStatus.Wishlist => "Wishlist",
        _ => status.ToString()
    };

    public static string FormatPriceCents(int? pricePaidCents)
    {
        if (pricePaidCents is null)
        {
            return string.Empty;
        }

        decimal dollars = pricePaidCents.Value / 100m;
        return dollars.ToString("C2", CultureInfo.GetCultureInfo("en-US"));
    }

    public static bool TryParsePriceToCents(string? input, out int? cents)
    {
        cents = null;
        if (string.IsNullOrWhiteSpace(input))
        {
            return true;
        }

        string cleaned = input.Trim().TrimStart('$').Replace(",", string.Empty, StringComparison.Ordinal);
        if (!decimal.TryParse(cleaned, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal value) || value < 0m)
        {
            return false;
        }

        decimal scaled = decimal.Round(value * 100m, 0, MidpointRounding.AwayFromZero);
        if (scaled > int.MaxValue)
        {
            return false;
        }

        cents = (int)scaled;
        return true;
    }
}

/// <summary>
/// Flattened read projection combining a <see cref="Entities.GameTitle"/> and one <see cref="Entities.PhysicalCopy"/>
/// for display in the main DataGrid, detail card and printable reports.
/// </summary>
public sealed record CatalogRow(
    int CopyId,
    int GameTitleId,
    string Title,
    GamePlatform Platform,
    string Edition,
    string? RegionRating,
    string? Barcode,
    DateOnly? ReleaseDate,
    string? Description,
    string? CoverArtFileName,
    string? PlayerCount,
    PreservationStatus SinglePlayer,
    MultiplayerMode MultiplayerMode,
    PreservationStatus OnlineOnly,
    PreservationStatus OfflinePlayable,
    PreservationStatus DownloadOrPatchRequired,
    PreservationStatus AccountRequired,
    string? FormatIntegrity,
    string? DlcVoucherStatus,
    string? TrophyAchievementNotes,
    string? BackwardCompatibilityNotes,
    string? PreservationNotes,
    DataSourceType DataSource,
    bool DoesItPlayChecked,
    DateOnly? LastVerifiedDate,
    OwnershipStatus OwnershipStatus,
    string CopyPurpose,
    string? MediaRevision,
    bool HasMedia,
    bool HasCase,
    bool HasCoverArt,
    bool HasManual,
    bool HasInserts,
    CopyCondition Condition,
    DateOnly? PurchaseDate,
    string? PurchaseStore,
    int? PricePaidCents,
    string? PurchaseNotes,
    PlayStatus PlayStatus,
    string? CopyNotes,
    IReadOnlyList<string> Tags)
{
    public string PlatformText => CatalogDisplay.FormatPlatform(Platform);

    public string OfflineText => CatalogDisplay.FormatPreservation(OfflinePlayable);

    public string DownloadText => CatalogDisplay.FormatPreservation(DownloadOrPatchRequired);

    public string AccountText => CatalogDisplay.FormatPreservation(AccountRequired);

    public string OwnershipText => CatalogDisplay.FormatOwnership(OwnershipStatus);

    public string MultiplayerText => CatalogDisplay.FormatMultiplayer(MultiplayerMode);

    public string PriceText => CatalogDisplay.FormatPriceCents(PricePaidCents);

    public string TagsText => Tags.Count == 0 ? string.Empty : string.Join(", ", Tags);

    public string CibSummary
    {
        get
        {
            var parts = new List<string>(5);
            if (HasMedia) { parts.Add("Media"); }
            if (HasCase) { parts.Add("Case"); }
            if (HasCoverArt) { parts.Add("Art"); }
            if (HasManual) { parts.Add("Manual"); }
            if (HasInserts) { parts.Add("Inserts"); }
            return parts.Count == 0 ? "None" : string.Join(", ", parts);
        }
    }
}

/// <summary>
/// Describes a potential duplicate release found by barcode or title/platform before saving a new game.
/// </summary>
public sealed record DuplicateMatch(
    int GameTitleId,
    string Title,
    GamePlatform Platform,
    string? Barcode,
    int ExistingCopyCount,
    string MatchReason);

public sealed record BatchCopyUpdate(
    OwnershipStatus? OwnershipStatus = null,
    PlayStatus? PlayStatus = null,
    CopyCondition? Condition = null,
    PreservationStatus? OfflinePlayable = null,
    PreservationStatus? DownloadOrPatchRequired = null,
    PreservationStatus? AccountRequired = null,
    bool? DoesItPlayChecked = null,
    string? AddTagName = null,
    string? RemoveTagName = null);
