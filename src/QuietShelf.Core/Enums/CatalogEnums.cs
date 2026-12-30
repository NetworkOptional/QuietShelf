namespace QuietShelf.Core.Enums;

public enum GamePlatform
{
    PS4 = 1,
    PS5 = 2,
    Switch = 3,
    Switch2 = 4,
    XboxOne = 5,
    XboxSeriesXS = 6
}

public enum PreservationStatus
{
    Unknown = 0,
    Yes = 1,
    No = 2,
    Partial = 3
}

public enum MultiplayerMode
{
    Unknown = 0,
    None = 1,
    Local = 2,
    Online = 3,
    LocalAndOnline = 4
}

public enum OwnershipStatus
{
    Owned = 1,
    PreOrdered = 2,
    Wishlist = 3
}

public enum CopyCondition
{
    Unknown = 0,
    Sealed = 1,
    Mint = 2,
    Good = 3,
    Fair = 4,
    Loose = 5
}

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
