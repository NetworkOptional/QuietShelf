using System.Collections.ObjectModel;
using System.Text.Json;
using Avalonia;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using QuietShelf.App.Theming;
using QuietShelf.Core.Entities;
using QuietShelf.Core.Enums;
using QuietShelf.Core.Interfaces;
using QuietShelf.Core.Models;
using QuietShelf.Core.Updates;
using QuietShelf.Data;

namespace QuietShelf.App.ViewModels;

/// <summary>
/// Primary MVVM view model coordinating catalog filtering, collection stats, cover art loading,
/// persisted UI/column preferences, network consent state and update checks.
/// </summary>
public sealed partial class MainWindowViewModel : ObservableObject
{
    private readonly ICatalogService _catalogService;
    private readonly ICoverArtService _coverArtService;
    private readonly IBackupService _backupService;
    private readonly INetworkConsentGate _consentGate;
    private readonly IUpdateCheckerService _updateChecker;
    private readonly IBarcodeDecoder _barcodeDecoder;
    private readonly ICatalogTransferService _transferService;
    private readonly ICatalogPdfService _pdfService;
    private readonly IPreservationLookupProvider _preservationLookup;
    private readonly IGameMetadataProvider _metadataLookup;
    private readonly IDbContextFactory<QuietShelfDbContext> _dbFactory;

    private bool _isLoadingPreferences;
    private List<CatalogRow> _allRows = [];
    private List<int> _selectedCopyIds = [];

    public Dictionary<string, double> SavedColumnWidths { get; } = new(StringComparer.OrdinalIgnoreCase);

    [ObservableProperty]
    private bool _allowNetworkLookups;

    [ObservableProperty]
    private bool _isCheckingUpdates;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string _statusText = "Network access is turned off. Offline mode active.";

    [ObservableProperty]
    private bool _isStatusError;

    partial void OnStatusTextChanged(string value)
    {
        IsStatusError = false;
    }

    public void SetErrorStatus(string message)
    {
        StatusText = message;
        IsStatusError = true;
    }

    [ObservableProperty]
    private int _totalTitleCount;

    [ObservableProperty]
    private int _totalCopyCount;

    [ObservableProperty]
    private int _offlineVerifiedCount;

    [ObservableProperty]
    private int _filteredCount;

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private string _selectedConsoleTab = "All";

    [ObservableProperty]
    private int _nintendoCopyCount;

    [ObservableProperty]
    private int _playStationCopyCount;

    [ObservableProperty]
    private int _xboxCopyCount;

    [ObservableProperty]
    private string _selectedPlatformFilter = "All";

    [ObservableProperty]
    private string _selectedOfflineFilter = "All";

    [ObservableProperty]
    private string _selectedDownloadFilter = "All";

    [ObservableProperty]
    private string _selectedAccountFilter = "All";

    [ObservableProperty]
    private string _selectedOwnershipFilter = "All";

    [ObservableProperty]
    private string _selectedPlayStatusFilter = "All";

    [ObservableProperty]
    private string _selectedTagFilter = "All";

    [ObservableProperty]
    private CatalogRow? _selectedRow;

    [ObservableProperty]
    private Bitmap? _selectedCoverBitmap;

    [ObservableProperty]
    private string _selectedTheme = "System";

    [ObservableProperty]
    private string _selectedRowDensity = "Normal";

    [ObservableProperty]
    private string _selectedFontSize = "Text: Medium";

    [ObservableProperty]
    private bool _showEditionColumn = true;

    [ObservableProperty]
    private bool _showCopyPurposeColumn = true;

    [ObservableProperty]
    private bool _showOwnershipColumn = true;

    [ObservableProperty]
    private bool _showOfflineColumn = true;

    [ObservableProperty]
    private bool _showDownloadColumn = true;

    [ObservableProperty]
    private bool _showAccountColumn = true;

    [ObservableProperty]
    private bool _showConditionColumn = true;

    [ObservableProperty]
    private bool _showPlayStatusColumn = true;

    [ObservableProperty]
    private bool _showRevisionColumn;

    [ObservableProperty]
    private bool _showPriceColumn;

    [ObservableProperty]
    private bool _showTagsColumn = true;

    public MainWindowViewModel(
        string appVersion,
        ICatalogService catalogService,
        ICoverArtService coverArtService,
        IBackupService backupService,
        INetworkConsentGate consentGate,
        IUpdateCheckerService updateChecker,
        IBarcodeDecoder barcodeDecoder,
        ICatalogTransferService transferService,
        ICatalogPdfService pdfService,
        IPreservationLookupProvider preservationLookup,
        IGameMetadataProvider metadataLookup,
        IDbContextFactory<QuietShelfDbContext> dbFactory)
    {
        AppVersion = appVersion;
        _catalogService = catalogService;
        _coverArtService = coverArtService;
        _backupService = backupService;
        _consentGate = consentGate;
        _updateChecker = updateChecker;
        _barcodeDecoder = barcodeDecoder;
        _transferService = transferService;
        _pdfService = pdfService;
        _preservationLookup = preservationLookup;
        _metadataLookup = metadataLookup;
        _dbFactory = dbFactory;
        _allowNetworkLookups = consentGate.IsGlobalNetworkEnabled;
    }

    public async Task LoadUiPreferencesAsync(CancellationToken cancellationToken = default)
    {
        _isLoadingPreferences = true;
        try
        {
            await using QuietShelfDbContext db = await _dbFactory.CreateDbContextAsync(cancellationToken);
            AppSettings? settings = await db.AppSettings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == 1, cancellationToken);
            if (settings is null)
            {
                return;
            }

            SelectedTheme = ThemePaletteManager.ToDisplayName(settings.Theme);
            ThemePaletteManager.Apply(SelectedTheme);

            if (RowDensityOptions.Contains(settings.RowDensity))
            {
                SelectedRowDensity = settings.RowDensity;
            }

            string loadedFontSize = LoadExtendedPreferences(settings.VisibleColumnsJson);
            if (FontSizeOptions.Contains(loadedFontSize))
            {
                SelectedFontSize = loadedFontSize;
            }

            ThemePaletteManager.ApplyFontSize(SelectedFontSize);
            AllowNetworkLookups = settings.AllowNetworkLookups;
        }
        finally
        {
            _isLoadingPreferences = false;
        }
    }

    public string AppVersion { get; }

    public string WindowTitle => $"QuietShelf {AppVersion} (Pre-release)";

    public ObservableCollection<CatalogRow> FilteredRows { get; } = [];

    public ObservableCollection<string> TagFilterOptions { get; } = ["All"];

    public IReadOnlyList<string> PlatformFilterOptions { get; } =
        ["All", "PS4", "PS5", "Switch", "Switch 2", "Xbox One", "Xbox Series X|S"];

    public IReadOnlyList<string> PreservationFilterOptions { get; } =
        ["All", "Yes", "No", "Partial", "Unknown"];

    public IReadOnlyList<string> OwnershipFilterOptions { get; } =
        ["All", "Owned", "Pre-Ordered", "Wishlist"];

    public IReadOnlyList<string> PlayStatusFilterOptions { get; } =
        ["All", "Unplayed", "Playing", "Beaten", "Completed", "Shelved"];

    public IReadOnlyList<string> ThemeOptions { get; } = ThemePaletteManager.ThemeNames;

    public IReadOnlyList<string> FontSizeOptions { get; } = ThemePaletteManager.FontSizeNames;

    public IReadOnlyList<string> RowDensityOptions { get; } = ["Compact", "Normal", "Comfortable"];

    public double GridRowHeight =>
        (SelectedRowDensity switch
        {
            "Compact" => 28,
            "Comfortable" => 44,
            _ => 36
        }) + (SelectedFontSize == "Text: Large" ? 6 : 0);

    public ICatalogService CatalogService => _catalogService;

    public ICoverArtService CoverArtService => _coverArtService;

    public IBarcodeDecoder BarcodeDecoder => _barcodeDecoder;

    public ICatalogTransferService TransferService => _transferService;

    public ICatalogPdfService PdfService => _pdfService;

    public IPreservationLookupProvider PreservationLookup => _preservationLookup;

    public IGameMetadataProvider MetadataLookup => _metadataLookup;

    public INetworkConsentGate ConsentGate => _consentGate;

    public IBackupService BackupService => _backupService;

    public IReadOnlyList<int> SelectedCopyIds => _selectedCopyIds;

    public bool HasSelectedRow => SelectedRow is not null;

    public bool HasCoverArt => SelectedCoverBitmap is not null;

    public bool CanBatchEdit => _selectedCopyIds.Count >= 2;

    public string BatchEditTooltip => CanBatchEdit
        ? $"Edit {_selectedCopyIds.Count} selected copies at once."
        : "Select 2 or more rows in the grid to batch edit.";

    public bool IsAllTabActive => SelectedConsoleTab == "All";
    public bool IsNintendoTabActive => SelectedConsoleTab == "Nintendo";
    public bool IsPlayStationTabActive => SelectedConsoleTab == "PlayStation";
    public bool IsXboxTabActive => SelectedConsoleTab == "Xbox";

    public string AllTabLabel => $"All ({TotalCopyCount})";
    public string NintendoTabLabel => $"Nintendo ({NintendoCopyCount})";
    public string PlayStationTabLabel => $"PlayStation ({PlayStationCopyCount})";
    public string XboxTabLabel => $"Xbox ({XboxCopyCount})";

    public bool HasAnyCopies => TotalCopyCount > 0;
    public bool HasNintendoCopies => NintendoCopyCount > 0;
    public bool HasPlayStationCopies => PlayStationCopyCount > 0;
    public bool HasXboxCopies => XboxCopyCount > 0;

    public string ClearAllMenuHeader => $"Clear _All Games ({TotalCopyCount})...";
    public string ClearNintendoMenuHeader => $"Clear All _Nintendo ({NintendoCopyCount})...";
    public string ClearPlayStationMenuHeader => $"Clear All _PlayStation ({PlayStationCopyCount})...";
    public string ClearXboxMenuHeader => $"Clear All _Xbox ({XboxCopyCount})...";

    public string ClearAllTooltip => HasAnyCopies
        ? $"Permanently delete all {TotalCopyCount} copies from your local database (typed confirmation required)."
        : "Your catalog is already empty.";

    public string ClearNintendoTooltip => HasNintendoCopies
        ? $"Permanently delete all {NintendoCopyCount} Nintendo Switch and Switch 2 copies (typed confirmation required)."
        : "No Nintendo copies are in your catalog.";

    public string ClearPlayStationTooltip => HasPlayStationCopies
        ? $"Permanently delete all {PlayStationCopyCount} PlayStation 4 and PlayStation 5 copies (typed confirmation required)."
        : "No PlayStation copies are in your catalog.";

    public string ClearXboxTooltip => HasXboxCopies
        ? $"Permanently delete all {XboxCopyCount} Xbox One and Xbox Series X|S copies (typed confirmation required)."
        : "No Xbox copies are in your catalog.";

    public bool HasActiveFilters =>
        !string.IsNullOrWhiteSpace(SearchText) ||
        SelectedConsoleTab != "All" ||
        SelectedPlatformFilter != "All" ||
        SelectedOfflineFilter != "All" ||
        SelectedDownloadFilter != "All" ||
        SelectedAccountFilter != "All" ||
        SelectedOwnershipFilter != "All" ||
        SelectedPlayStatusFilter != "All" ||
        SelectedTagFilter != "All";

    public string ClearFiltersTooltip => HasActiveFilters
        ? "Clear all active search and filter selections."
        : "No filters are active.";

    public string CheckUpdatesTooltip => AllowNetworkLookups
        ? "Check GitHub releases for a newer version of QuietShelf. Inform only, never downloads."
        : "Network access is currently off. Click to prompt before enabling Network Allowed to check for updates.";

    public bool CanCheckForUpdates => AllowNetworkLookups && !IsCheckingUpdates;

    public string CollectionSummaryText =>
        $"Showing {FilteredCount} of {TotalCopyCount} copies ({TotalTitleCount} titles, {OfflineVerifiedCount} offline verified)";

    public void UpdateSelectedCopyIds(IReadOnlyList<int> copyIds)
    {
        _selectedCopyIds = copyIds.ToList();
        OnPropertyChanged(nameof(CanBatchEdit));
        OnPropertyChanged(nameof(BatchEditTooltip));
    }

    partial void OnAllowNetworkLookupsChanged(bool value)
    {
        _consentGate.SetGlobalNetworkEnabled(value);
        _consentGate.SetScopeAllowed(NetworkFeatureScope.UpdateCheck, value);
        _consentGate.SetScopeAllowed(NetworkFeatureScope.DoesItPlayLookup, value);
        _consentGate.SetScopeAllowed(NetworkFeatureScope.MetadataLookup, value);
        OnPropertyChanged(nameof(CheckUpdatesTooltip));
        OnPropertyChanged(nameof(CanCheckForUpdates));
        CheckForUpdatesCommand.NotifyCanExecuteChanged();

        StatusText = value
            ? "Network lookups allowed. Manual checks are enabled."
            : "Network access is turned off. Offline mode active.";

        if (!_isLoadingPreferences)
        {
            _ = PersistUiPreferencesAsync();
        }
    }

    partial void OnIsCheckingUpdatesChanged(bool value)
    {
        OnPropertyChanged(nameof(CanCheckForUpdates));
        CheckForUpdatesCommand.NotifyCanExecuteChanged();
    }

    partial void OnSelectedThemeChanged(string value)
    {
        ThemePaletteManager.Apply(value);

        if (!_isLoadingPreferences)
        {
            _ = PersistUiPreferencesAsync();
        }
    }

    partial void OnSelectedRowDensityChanged(string value)
    {
        OnPropertyChanged(nameof(GridRowHeight));
        if (!_isLoadingPreferences)
        {
            _ = PersistUiPreferencesAsync();
        }
    }

    partial void OnSelectedFontSizeChanged(string value)
    {
        ThemePaletteManager.ApplyFontSize(value);
        OnPropertyChanged(nameof(GridRowHeight));
        if (!_isLoadingPreferences)
        {
            _ = PersistUiPreferencesAsync();
        }
    }

    public void ResetColumnWidths()
    {
        SavedColumnWidths.Clear();
        if (!_isLoadingPreferences)
        {
            _ = PersistUiPreferencesAsync();
        }
    }

    public void SaveColumnWidth(string header, double width)
    {
        if (string.IsNullOrWhiteSpace(header) || double.IsNaN(width) || width < 60)
        {
            return;
        }

        SavedColumnWidths[header] = Math.Round(width, 1);
        if (!_isLoadingPreferences)
        {
            _ = PersistUiPreferencesAsync();
        }
    }

    private string LoadExtendedPreferences(string? json)
    {
        SavedColumnWidths.Clear();
        if (string.IsNullOrWhiteSpace(json))
        {
            return "Text: Medium";
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("columnWidths", out JsonElement cols) && cols.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty col in cols.EnumerateObject())
                {
                    if (col.Value.ValueKind == JsonValueKind.Number && col.Value.TryGetDouble(out double w) && w >= 60)
                    {
                        SavedColumnWidths[col.Name] = w;
                    }
                }
            }

            if (doc.RootElement.TryGetProperty("fontSize", out JsonElement prop) && prop.ValueKind == JsonValueKind.String)
            {
                return prop.GetString() ?? "Text: Medium";
            }
        }
        catch (JsonException)
        {
            // Ignore malformed preference JSON and fall back to default.
        }

        return "Text: Medium";
    }

    private async Task PersistUiPreferencesAsync()
    {
        try
        {
            await using QuietShelfDbContext db = await _dbFactory.CreateDbContextAsync();
            AppSettings? settings = await db.AppSettings.FirstOrDefaultAsync(x => x.Id == 1);
            if (settings is null)
            {
                settings = new AppSettings { Id = 1 };
                db.AppSettings.Add(settings);
            }

            settings.AllowNetworkLookups = AllowNetworkLookups;
            settings.AllowDoesItPlayLookup = AllowNetworkLookups;
            settings.AllowMetadataLookup = AllowNetworkLookups;
            settings.Theme = ThemePaletteManager.ParseThemeMode(SelectedTheme);
            settings.RowDensity = SelectedRowDensity;
            settings.VisibleColumnsJson = JsonSerializer.Serialize(new
            {
                fontSize = SelectedFontSize,
                columnWidths = SavedColumnWidths
            });
            settings.UpdatedUtc = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync();
        }
        catch (Exception)
        {
            // Keep UI responsive even if preference write is momentarily contended.
        }
    }

    partial void OnSearchTextChanged(string value) => ApplyFilters();
    partial void OnSelectedPlatformFilterChanged(string value) => ApplyFilters();
    partial void OnSelectedOfflineFilterChanged(string value) => ApplyFilters();
    partial void OnSelectedDownloadFilterChanged(string value) => ApplyFilters();
    partial void OnSelectedAccountFilterChanged(string value) => ApplyFilters();
    partial void OnSelectedConsoleTabChanged(string value)
    {
        OnPropertyChanged(nameof(IsAllTabActive));
        OnPropertyChanged(nameof(IsNintendoTabActive));
        OnPropertyChanged(nameof(IsPlayStationTabActive));
        OnPropertyChanged(nameof(IsXboxTabActive));

        if (SelectedPlatformFilter != "All" && !PlatformMatchesConsoleTab(SelectedPlatformFilter, value))
        {
            SelectedPlatformFilter = "All";
            return;
        }

        ApplyFilters();
    }

    private static bool PlatformMatchesConsoleTab(string platformText, string consoleTab) => consoleTab switch
    {
        "Nintendo" => platformText is "Switch" or "Switch 2",
        "PlayStation" => platformText is "PS4" or "PS5",
        "Xbox" => platformText is "Xbox One" or "Xbox Series X|S",
        _ => true
    };

    private static bool PlatformMatchesConsoleTab(GamePlatform platform, string consoleTab) => consoleTab switch
    {
        "Nintendo" => platform is GamePlatform.Switch or GamePlatform.Switch2,
        "PlayStation" => platform is GamePlatform.PS4 or GamePlatform.PS5,
        "Xbox" => platform is GamePlatform.XboxOne or GamePlatform.XboxSeriesXS,
        _ => true
    };

    partial void OnSelectedOwnershipFilterChanged(string value) => ApplyFilters();
    partial void OnSelectedPlayStatusFilterChanged(string value) => ApplyFilters();
    partial void OnSelectedTagFilterChanged(string value) => ApplyFilters();

    partial void OnSelectedRowChanged(CatalogRow? value)
    {
        OnPropertyChanged(nameof(HasSelectedRow));
        LoadSelectedCoverBitmap(value?.CoverArtFileName);
    }

    public async Task RefreshCollectionAsync(int? selectCopyId = null, CancellationToken cancellationToken = default)
    {
        int? previousId = selectCopyId ?? SelectedRow?.CopyId;

        IReadOnlyList<CatalogRow> rows = await _catalogService.GetAllRowsAsync(cancellationToken);
        _allRows = rows.ToList();

        TotalCopyCount = _allRows.Count;
        TotalTitleCount = _allRows.Select(r => r.GameTitleId).Distinct().Count();
        OfflineVerifiedCount = _allRows.Count(r => r.OfflinePlayable == PreservationStatus.Yes);
        NintendoCopyCount = _allRows.Count(r => r.Platform is GamePlatform.Switch or GamePlatform.Switch2);
        PlayStationCopyCount = _allRows.Count(r => r.Platform is GamePlatform.PS4 or GamePlatform.PS5);
        XboxCopyCount = _allRows.Count(r => r.Platform is GamePlatform.XboxOne or GamePlatform.XboxSeriesXS);
        OnPropertyChanged(nameof(AllTabLabel));
        OnPropertyChanged(nameof(NintendoTabLabel));
        OnPropertyChanged(nameof(PlayStationTabLabel));
        OnPropertyChanged(nameof(XboxTabLabel));
        OnPropertyChanged(nameof(HasAnyCopies));
        OnPropertyChanged(nameof(HasNintendoCopies));
        OnPropertyChanged(nameof(HasPlayStationCopies));
        OnPropertyChanged(nameof(HasXboxCopies));
        OnPropertyChanged(nameof(ClearAllMenuHeader));
        OnPropertyChanged(nameof(ClearNintendoMenuHeader));
        OnPropertyChanged(nameof(ClearPlayStationMenuHeader));
        OnPropertyChanged(nameof(ClearXboxMenuHeader));
        OnPropertyChanged(nameof(ClearAllTooltip));
        OnPropertyChanged(nameof(ClearNintendoTooltip));
        OnPropertyChanged(nameof(ClearPlayStationTooltip));
        OnPropertyChanged(nameof(ClearXboxTooltip));

        IReadOnlyList<string> tags = await _catalogService.GetAllTagNamesAsync(cancellationToken);
        string previousTagFilter = SelectedTagFilter;
        TagFilterOptions.Clear();
        TagFilterOptions.Add("All");
        foreach (string tag in tags)
        {
            TagFilterOptions.Add(tag);
        }

        SelectedTagFilter = TagFilterOptions.Contains(previousTagFilter) ? previousTagFilter : "All";

        ApplyFilters(previousId);

        UpdateState state = _updateChecker.GetCurrentState();
        if (state.Newer && !string.IsNullOrEmpty(state.Latest))
        {
            StatusText = $"QuietShelf {state.Latest} is available on GitHub releases.";
        }
    }

    public async Task SetCoverArtForSelectedAsync(string sourceImagePath, CancellationToken cancellationToken = default)
    {
        if (SelectedRow is null)
        {
            return;
        }

        CatalogRow current = SelectedRow;
        string? previousCover = current.CoverArtFileName;
        string newCoverFileName = await _coverArtService.ImportCoverArtAsync(sourceImagePath, cancellationToken);

        (GameTitle title, PhysicalCopy copy) = ToEditableEntities(current);
        title.CoverArtFileName = newCoverFileName;

        await _catalogService.UpdateTitleAndCopyAsync(title, copy, current.Tags, cancellationToken);

        bool previousStillReferenced = _allRows.Any(r =>
            r.GameTitleId != current.GameTitleId &&
            string.Equals(r.CoverArtFileName, previousCover, StringComparison.Ordinal));
        _coverArtService.DeleteCoverArtIfUnused(previousCover, previousStillReferenced);

        await RefreshCollectionAsync(current.CopyId, cancellationToken);
        StatusText = $"Updated cover art for {current.Title}.";
    }

    public async Task RemoveCoverArtForSelectedAsync(CancellationToken cancellationToken = default)
    {
        if (SelectedRow is null || string.IsNullOrWhiteSpace(SelectedRow.CoverArtFileName))
        {
            return;
        }

        CatalogRow current = SelectedRow;
        string? previousCover = current.CoverArtFileName;

        (GameTitle title, PhysicalCopy copy) = ToEditableEntities(current);
        title.CoverArtFileName = null;

        await _catalogService.UpdateTitleAndCopyAsync(title, copy, current.Tags, cancellationToken);

        bool previousStillReferenced = _allRows.Any(r =>
            r.GameTitleId != current.GameTitleId &&
            string.Equals(r.CoverArtFileName, previousCover, StringComparison.Ordinal));
        _coverArtService.DeleteCoverArtIfUnused(previousCover, previousStillReferenced);

        await RefreshCollectionAsync(current.CopyId, cancellationToken);
        StatusText = $"Removed cover art for {current.Title}.";
    }

    public async Task DeleteSelectedCopyAsync(CancellationToken cancellationToken = default)
    {
        if (SelectedRow is null)
        {
            return;
        }

        string title = SelectedRow.Title;
        int copyId = SelectedRow.CopyId;
        await _catalogService.DeleteCopyAsync(copyId, cancellationToken);
        await RefreshCollectionAsync(cancellationToken: cancellationToken);
        StatusText = $"Deleted copy of {title}.";
    }

    public async Task ClearCatalogAsync(CatalogClearScope scope, CancellationToken cancellationToken = default)
    {
        CatalogClearResult result = await _catalogService.ClearCatalogAsync(scope, cancellationToken);
        foreach (string coverFile in result.OrphanedCoverArtFiles)
        {
            _coverArtService.DeleteCoverArtIfUnused(coverFile, isStillReferenced: false);
        }

        await RefreshCollectionAsync(cancellationToken: cancellationToken);
        string scopeLabel = scope switch
        {
            CatalogClearScope.Nintendo => "Nintendo",
            CatalogClearScope.PlayStation => "PlayStation",
            CatalogClearScope.Xbox => "Xbox",
            _ => "all"
        };

        StatusText = result.DeletedCopies == 0
            ? $"No {scopeLabel} copies were found to clear."
            : $"Cleared {result.DeletedCopies} {scopeLabel} copies ({result.DeletedTitles} titles).";
    }

    [RelayCommand(CanExecute = nameof(HasActiveFilters))]
    private void ClearFilters()
    {
        SearchText = string.Empty;
        SelectedConsoleTab = "All";
        SelectedPlatformFilter = "All";
        SelectedOfflineFilter = "All";
        SelectedDownloadFilter = "All";
        SelectedAccountFilter = "All";
        SelectedOwnershipFilter = "All";
        SelectedPlayStatusFilter = "All";
        SelectedTagFilter = "All";
    }

    [RelayCommand(CanExecute = nameof(CanCheckForUpdates))]
    private async Task CheckForUpdatesAsync()
    {
        IsCheckingUpdates = true;
        StatusText = "Checking GitHub releases for a newer version...";

        try
        {
            UpdateState state = await _updateChecker.CheckNowAsync();
            if (!string.IsNullOrEmpty(state.Error))
            {
                SetErrorStatus($"Update check failed: {state.Error}");
            }
            else if (state.Newer && !string.IsNullOrEmpty(state.Latest))
            {
                StatusText = $"QuietShelf {state.Latest} is available. Current version is {state.Current}.";
            }
            else
            {
                StatusText = $"QuietShelf {state.Current} is up to date.";
            }
        }
        finally
        {
            IsCheckingUpdates = false;
        }
    }

    private void ApplyFilters(int? preferredSelectionCopyId = null)
    {
        IEnumerable<CatalogRow> query = _allRows;

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            string term = SearchText.Trim();
            query = query.Where(r =>
                r.Title.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                r.PlatformText.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                r.Edition.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                (r.Barcode?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (r.PreservationNotes?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (r.CopyNotes?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                r.Tags.Any(t => t.Contains(term, StringComparison.OrdinalIgnoreCase)));
        }

        if (SelectedConsoleTab != "All")
        {
            query = query.Where(r => PlatformMatchesConsoleTab(r.Platform, SelectedConsoleTab));
        }

        if (SelectedPlatformFilter != "All")
        {
            query = query.Where(r => string.Equals(r.PlatformText, SelectedPlatformFilter, StringComparison.Ordinal));
        }

        if (SelectedOfflineFilter != "All")
        {
            query = query.Where(r => string.Equals(r.OfflineText, SelectedOfflineFilter, StringComparison.Ordinal));
        }

        if (SelectedDownloadFilter != "All")
        {
            query = query.Where(r => string.Equals(r.DownloadText, SelectedDownloadFilter, StringComparison.Ordinal));
        }

        if (SelectedAccountFilter != "All")
        {
            query = query.Where(r => string.Equals(r.AccountText, SelectedAccountFilter, StringComparison.Ordinal));
        }

        if (SelectedOwnershipFilter != "All")
        {
            query = query.Where(r => string.Equals(r.OwnershipText, SelectedOwnershipFilter, StringComparison.Ordinal));
        }

        if (SelectedPlayStatusFilter != "All")
        {
            query = query.Where(r => string.Equals(r.PlayStatus.ToString(), SelectedPlayStatusFilter, StringComparison.Ordinal));
        }

        if (SelectedTagFilter != "All")
        {
            query = query.Where(r => r.Tags.Any(t => string.Equals(t, SelectedTagFilter, StringComparison.OrdinalIgnoreCase)));
        }

        List<CatalogRow> filtered = query.ToList();
        FilteredRows.Clear();
        foreach (CatalogRow row in filtered)
        {
            FilteredRows.Add(row);
        }

        FilteredCount = filtered.Count;
        OnPropertyChanged(nameof(CollectionSummaryText));
        OnPropertyChanged(nameof(HasActiveFilters));
        OnPropertyChanged(nameof(ClearFiltersTooltip));
        ClearFiltersCommand.NotifyCanExecuteChanged();

        int? targetId = preferredSelectionCopyId ?? SelectedRow?.CopyId;
        SelectedRow = targetId.HasValue
            ? filtered.FirstOrDefault(r => r.CopyId == targetId.Value) ?? filtered.FirstOrDefault()
            : filtered.FirstOrDefault();
    }

    private void LoadSelectedCoverBitmap(string? fileName)
    {
        Bitmap? oldBitmap = SelectedCoverBitmap;
        string? path = _coverArtService.ResolveCoverArtPath(fileName);
        SelectedCoverBitmap = path is not null ? new Bitmap(path) : null;
        oldBitmap?.Dispose();
        OnPropertyChanged(nameof(HasCoverArt));
    }

    public static (GameTitle Title, PhysicalCopy Copy) ToEditableEntities(CatalogRow row)
    {
        var title = new GameTitle
        {
            Id = row.GameTitleId,
            Title = row.Title,
            Platform = row.Platform,
            Edition = row.Edition,
            RegionRating = row.RegionRating,
            Barcode = row.Barcode,
            ReleaseDate = row.ReleaseDate,
            Description = row.Description,
            CoverArtFileName = row.CoverArtFileName,
            PlayerCount = row.PlayerCount,
            SinglePlayer = row.SinglePlayer,
            MultiplayerMode = row.MultiplayerMode,
            OnlineOnly = row.OnlineOnly,
            OfflinePlayable = row.OfflinePlayable,
            DownloadOrPatchRequired = row.DownloadOrPatchRequired,
            AccountRequired = row.AccountRequired,
            FormatIntegrity = row.FormatIntegrity,
            DlcVoucherStatus = row.DlcVoucherStatus,
            TrophyAchievementNotes = row.TrophyAchievementNotes,
            BackwardCompatibilityNotes = row.BackwardCompatibilityNotes,
            PreservationNotes = row.PreservationNotes,
            DataSource = row.DataSource,
            DoesItPlayChecked = row.DoesItPlayChecked,
            LastVerifiedDate = row.LastVerifiedDate
        };

        var copy = new PhysicalCopy
        {
            Id = row.CopyId,
            GameTitleId = row.GameTitleId,
            OwnershipStatus = row.OwnershipStatus,
            CopyPurpose = row.CopyPurpose,
            MediaRevision = row.MediaRevision,
            HasMedia = row.HasMedia,
            HasCase = row.HasCase,
            HasCoverArt = row.HasCoverArt,
            HasManual = row.HasManual,
            HasInserts = row.HasInserts,
            Condition = row.Condition,
            PurchaseDate = row.PurchaseDate,
            PurchaseStore = row.PurchaseStore,
            PricePaidCents = row.PricePaidCents,
            PurchaseNotes = row.PurchaseNotes,
            PlayStatus = row.PlayStatus,
            CopyNotes = row.CopyNotes
        };

        return (title, copy);
    }
}
