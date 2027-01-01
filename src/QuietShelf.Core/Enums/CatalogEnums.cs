namespace QuietShelf.Core.Enums;

/// <summary>
/// Supported physical console platforms tracked by QuietShelf.
/// </summary>
public enum GamePlatform
{
    PS4 = 1,
    PS5 = 2,
    Switch = 3,
    Switch2 = 4,
    XboxOne = 5,
    XboxSeriesXS = 6
}

/// <summary>
/// Four-state verdict used for physical preservation checks (Offline Playable, Download Required and Account Required).
/// </summary>
public enum PreservationStatus
{
    Unknown = 0,
    Yes = 1,
    No = 2,
    Partial = 3
}

/// <summary>
/// Local or online multiplayer capabilities documented on the release.
/// </summary>
public enum MultiplayerMode
{
    Unknown = 0,
    None = 1,
    Local = 2,
    Online = 3,
    LocalAndOnline = 4
}

/// <summary>
/// Tracks whether a physical copy is currently owned, pre-ordered or on a wishlist.
/// </summary>
public enum OwnershipStatus
{
    Owned = 1,
    PreOrdered = 2,
    Wishlist = 3
}

/// <summary>
/// Physical condition grading for an individual disc or cartridge copy.
/// </summary>
public enum CopyCondition
{
    Unknown = 0,
    Sealed = 1,
    Mint = 2,
    Good = 3,
    Fair = 4,
    Loose = 5
}

/// <summary>
/// Personal play progress for an individual physical copy.
/// </summary>
public enum PlayStatus
{
    Unplayed = 0,
    Playing = 1,
    Beaten = 2,
    Completed = 3,
    Shelved = 4
}

public enum DataSourceType
{
    Manual = 0,
    WebLookup = 1,
    Imported = 2,
    Mixed = 3
}

/// <summary>
/// Persisted application color theme selection, including original collector palettes.
/// </summary>
public enum AppThemeMode
{
    System = 0,
    Light = 1,
    Dark = 2,
    CrtAmber = 3,
    ArcadeMidnight = 4,
    CartridgeSlate = 5,
    ForestShelf = 6,
    CrimsonCollector = 7
}

/// <summary>
/// Target platform scope for destructive Clear Catalog operations.
/// </summary>
public enum CatalogClearScope
{
    All = 0,
    Nintendo = 1,
    PlayStation = 2,
    Xbox = 3
}
