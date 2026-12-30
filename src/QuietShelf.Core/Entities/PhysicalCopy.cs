using QuietShelf.Core.Enums;

namespace QuietShelf.Core.Entities;

public sealed class PhysicalCopy
{
    public int Id { get; set; }

    public int GameTitleId { get; set; }

    public GameTitle? GameTitle { get; set; }

    public OwnershipStatus OwnershipStatus { get; set; } = OwnershipStatus.Owned;

    public string CopyPurpose { get; set; } = "Play Copy";

    public string? MediaRevision { get; set; }

    public bool HasMedia { get; set; } = true;

    public bool HasCase { get; set; } = true;

    public bool HasCoverArt { get; set; } = true;

    public bool HasManual { get; set; }

    public bool HasInserts { get; set; }

    public CopyCondition Condition { get; set; } = CopyCondition.Good;

    public DateOnly? PurchaseDate { get; set; }

    public string? PurchaseStore { get; set; }

    /// <summary>
    /// Purchase price stored as whole cents (never floating point).
    /// </summary>
    public int? PricePaidCents { get; set; }

    public string? PurchaseNotes { get; set; }

    public PlayStatus PlayStatus { get; set; } = PlayStatus.Unplayed;

    public string? CopyNotes { get; set; }

    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset UpdatedUtc { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<Tag> Tags { get; set; } = [];
}
