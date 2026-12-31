using QuietShelf.Core.Enums;

namespace QuietShelf.Core.Entities;

/// <summary>
/// Represents a physical console game release shared by one or more <see cref="PhysicalCopy"/> records.
/// Holds platform, barcode, cover art reference and offline preservation test metadata.
/// </summary>
public sealed class GameTitle
{
    public int Id { get; set; }

    public required string Title { get; set; }

    public GamePlatform Platform { get; set; }

    public string Edition { get; set; } = "Standard";

    public string? RegionRating { get; set; }

    public string? Barcode { get; set; }

    public DateOnly? ReleaseDate { get; set; }

    public string? Description { get; set; }

    public string? CoverArtFileName { get; set; }

    public string? PlayerCount { get; set; }

    public PreservationStatus SinglePlayer { get; set; } = PreservationStatus.Unknown;

    public MultiplayerMode MultiplayerMode { get; set; } = MultiplayerMode.Unknown;

    public PreservationStatus OnlineOnly { get; set; } = PreservationStatus.Unknown;

    public PreservationStatus OfflinePlayable { get; set; } = PreservationStatus.Unknown;

    public PreservationStatus DownloadOrPatchRequired { get; set; } = PreservationStatus.Unknown;

    public PreservationStatus AccountRequired { get; set; } = PreservationStatus.Unknown;

    public string? FormatIntegrity { get; set; }

    public string? DlcVoucherStatus { get; set; }

    public string? TrophyAchievementNotes { get; set; }

    public string? BackwardCompatibilityNotes { get; set; }

    public string? PreservationNotes { get; set; }

    public DataSourceType DataSource { get; set; } = DataSourceType.Manual;

    public bool DoesItPlayChecked { get; set; }

    public DateOnly? LastVerifiedDate { get; set; }

    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset UpdatedUtc { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<PhysicalCopy> Copies { get; set; } = [];
}
