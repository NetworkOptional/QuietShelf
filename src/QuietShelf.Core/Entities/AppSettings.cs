using QuietShelf.Core.Enums;

namespace QuietShelf.Core.Entities;

/// <summary>
/// Stores local user preferences persisted in SQLite (singleton row Id = 1),
/// including theme, text size, row density, column widths and opt-in network consent.
/// </summary>
public sealed class AppSettings
{
    public int Id { get; set; } = 1;

    public bool AllowNetworkLookups { get; set; }

    public bool AllowDoesItPlayLookup { get; set; }

    public bool AllowMetadataLookup { get; set; }

    public bool PromptBeforeEveryNetworkRequest { get; set; } = true;

    public bool WarnOnDuplicateBarcode { get; set; } = true;

    public AppThemeMode Theme { get; set; } = AppThemeMode.System;

    public string RowDensity { get; set; } = "Normal";

    public string? VisibleColumnsJson { get; set; }

    public DateTimeOffset UpdatedUtc { get; set; } = DateTimeOffset.UtcNow;
}
