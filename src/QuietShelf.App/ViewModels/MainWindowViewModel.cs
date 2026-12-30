using Avalonia;
using Avalonia.Styling;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using QuietShelf.Core.Interfaces;
using QuietShelf.Core.Updates;
using QuietShelf.Data;

namespace QuietShelf.App.ViewModels;

public sealed partial class MainWindowViewModel : ObservableObject
{
    private readonly QuietShelfDbContext _dbContext;
    private readonly INetworkConsentGate _consentGate;
    private readonly IUpdateCheckerService _updateChecker;

    [ObservableProperty]
    private bool _allowNetworkLookups;

    [ObservableProperty]
    private bool _isCheckingUpdates;

    [ObservableProperty]
    private string _updateStatusText = "Network access is turned off. Offline mode active.";

    [ObservableProperty]
    private int _titleCount;

    [ObservableProperty]
    private int _copyCount;

    public MainWindowViewModel(
        string appVersion,
        QuietShelfDbContext dbContext,
        INetworkConsentGate consentGate,
        IUpdateCheckerService updateChecker)
    {
        AppVersion = appVersion;
        _dbContext = dbContext;
        _consentGate = consentGate;
        _updateChecker = updateChecker;
        _allowNetworkLookups = consentGate.IsGlobalNetworkEnabled;
    }

    public string AppVersion { get; }

    public string WindowTitle => $"QuietShelf {AppVersion} (Pre-release)";

    public string NetworkStatusLabel => AllowNetworkLookups ? "Network: Allowed" : "Network: Off (Offline Mode)";

    public string CheckUpdatesTooltip => AllowNetworkLookups
        ? "Check GitHub releases for a newer version of QuietShelf. Inform only, never downloads."
        : "Turn on Allow Network Lookups first to check for updates.";

    public bool CanCheckForUpdates => AllowNetworkLookups && !IsCheckingUpdates;

    partial void OnAllowNetworkLookupsChanged(bool value)
    {
        _consentGate.SetGlobalNetworkEnabled(value);
        _consentGate.SetScopeAllowed(NetworkFeatureScope.UpdateCheck, value);
        OnPropertyChanged(nameof(NetworkStatusLabel));
        OnPropertyChanged(nameof(CheckUpdatesTooltip));
        OnPropertyChanged(nameof(CanCheckForUpdates));
        CheckForUpdatesCommand.NotifyCanExecuteChanged();

        UpdateStatusText = value
            ? "Network lookups allowed. Manual checks are enabled."
            : "Network access is turned off. Offline mode active.";
    }

    partial void OnIsCheckingUpdatesChanged(bool value)
    {
        OnPropertyChanged(nameof(CanCheckForUpdates));
        CheckForUpdatesCommand.NotifyCanExecuteChanged();
    }

    public async Task LoadSummaryAsync(CancellationToken cancellationToken = default)
    {
        TitleCount = await _dbContext.GameTitles.CountAsync(cancellationToken);
        CopyCount = await _dbContext.PhysicalCopies.CountAsync(cancellationToken);

        UpdateState state = _updateChecker.GetCurrentState();
        if (state.Newer && !string.IsNullOrEmpty(state.Latest))
        {
            UpdateStatusText = $"QuietShelf {state.Latest} is available on GitHub releases.";
        }
    }

    [RelayCommand(CanExecute = nameof(CanCheckForUpdates))]
    private async Task CheckForUpdatesAsync()
    {
        IsCheckingUpdates = true;
        UpdateStatusText = "Checking GitHub releases for a newer version...";

        try
        {
            UpdateState state = await _updateChecker.CheckNowAsync();
            if (!string.IsNullOrEmpty(state.Error))
            {
                UpdateStatusText = $"Update check failed: {state.Error}";
            }
            else if (state.Newer && !string.IsNullOrEmpty(state.Latest))
            {
                UpdateStatusText = $"QuietShelf {state.Latest} is available. Current version is {state.Current}.";
            }
            else
            {
                UpdateStatusText = $"QuietShelf {state.Current} is up to date.";
            }
        }
        finally
        {
            IsCheckingUpdates = false;
        }
    }

    [RelayCommand]
    private static void SetTheme(string? mode)
    {
        if (Application.Current is null)
        {
            return;
        }

        Application.Current.RequestedThemeVariant = mode switch
        {
            "Light" => ThemeVariant.Light,
            "Dark" => ThemeVariant.Dark,
            _ => ThemeVariant.Default
        };
    }
}
