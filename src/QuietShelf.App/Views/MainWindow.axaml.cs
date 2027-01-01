using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using QuietShelf.App.ViewModels;
using QuietShelf.Core.Enums;
using QuietShelf.Core.Models;

namespace QuietShelf.App.Views;

/// <summary>
/// Code-behind for the main window handling native file pickers, modal dialogs, Windows menu actions,
/// keyboard shortcuts and DataGrid column-width persistence.
/// </summary>
public sealed partial class MainWindow : Window
{
    private bool _columnTrackingAttached;

    public MainWindow()
    {
        InitializeComponent();
        KeyDown += OnWindowKeyDown;
        Opened += OnWindowOpened;
        Closing += OnWindowClosing;
    }

    private MainWindowViewModel? ViewModel => DataContext as MainWindowViewModel;

    private void OnWindowOpened(object? sender, EventArgs e)
    {
        if (_columnTrackingAttached || ViewModel is null)
        {
            return;
        }

        _columnTrackingAttached = true;
        foreach (DataGridColumn col in CatalogGrid.Columns)
        {
            if (col.Header is string header &&
                ViewModel.SavedColumnWidths.TryGetValue(header, out double savedWidth) &&
                savedWidth >= col.MinWidth)
            {
                col.Width = new DataGridLength(savedWidth);
            }
        }

        CatalogGrid.AddHandler(PointerReleasedEvent, OnGridPointerReleased, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
    }

    private void OnGridPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        PersistResizedColumns();
    }

    private void OnWindowClosing(object? sender, WindowClosingEventArgs e)
    {
        PersistResizedColumns();
    }

    private void PersistResizedColumns()
    {
        if (ViewModel is null)
        {
            return;
        }

        foreach (DataGridColumn col in CatalogGrid.Columns)
        {
            if (col.Header is string header && col.Width.IsAbsolute && col.Width.Value >= col.MinWidth)
            {
                if (!ViewModel.SavedColumnWidths.TryGetValue(header, out double existing) ||
                    Math.Abs(existing - col.Width.Value) > 0.5)
                {
                    ViewModel.SaveColumnWidth(header, col.Width.Value);
                }
            }
        }
    }

    private async void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers == KeyModifiers.Control && e.Key == Key.N)
        {
            e.Handled = true;
            await OpenGameEditorAsync(GameEditorMode.AddNew, null);
        }
        else if (e.KeyModifiers == KeyModifiers.Control && e.Key == Key.B)
        {
            e.Handled = true;
            await ScanBarcodeAndAddGameAsync();
        }
        else if (e.KeyModifiers == KeyModifiers.Control && e.Key == Key.F)
        {
            e.Handled = true;
            SearchBox.Focus();
            SearchBox.SelectAll();
        }
        else if (e.Key == Key.F1)
        {
            e.Handled = true;
            UserGuideWindow dialog = new();
            await dialog.ShowDialog(this);
        }
        else if (e.Key == Key.Delete && !SearchBox.IsFocused && ViewModel?.SelectedRow is not null)
        {
            e.Handled = true;
            OnDeleteSelectedClicked(this, new RoutedEventArgs());
        }
    }

    private void OnExitClicked(object? sender, RoutedEventArgs e)
    {
        Close();
    }

    private void OnFindMenuClicked(object? sender, RoutedEventArgs e)
    {
        SearchBox.Focus();
        SearchBox.SelectAll();
    }

    private void OnViewMenuOpened(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is null)
        {
            return;
        }

        SyncRadioMenu(TextSizeMenu, ViewModel.SelectedFontSize);
        SyncRadioMenu(RowDensityMenu, ViewModel.SelectedRowDensity);
        SyncRadioMenu(ThemeMenu, ViewModel.SelectedTheme);
    }

    private static void SyncRadioMenu(MenuItem parent, string selectedTag)
    {
        foreach (object? item in parent.Items)
        {
            if (item is MenuItem child && child.Tag is string tag)
            {
                child.IsChecked = string.Equals(tag, selectedTag, StringComparison.Ordinal);
            }
        }
    }

    private void OnSelectTextSizeClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is not null && sender is MenuItem { Tag: string tag })
        {
            ViewModel.SelectedFontSize = tag;
        }
    }

    private void OnSelectRowDensityClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is not null && sender is MenuItem { Tag: string tag })
        {
            ViewModel.SelectedRowDensity = tag;
        }
    }

    private void OnSelectThemeClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is not null && sender is MenuItem { Tag: string tag })
        {
            ViewModel.SelectedTheme = tag;
        }
    }

    private void OnResetColumnWidthsClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is null)
        {
            return;
        }

        ViewModel.ResetColumnWidths();
        foreach (DataGridColumn col in CatalogGrid.Columns)
        {
            col.Width = DataGridLength.Auto;
        }

        ViewModel.StatusText = "Reset all column widths to automatic sizing.";
    }

    private async void OnOpenWebsiteClicked(object? sender, RoutedEventArgs e)
    {
        await Launcher.LaunchUriAsync(new Uri("https://networkoptional.com"));
    }

    private async void OnOpenGitHubClicked(object? sender, RoutedEventArgs e)
    {
        await Launcher.LaunchUriAsync(new Uri("https://github.com/NetworkOptional"));
    }

    private async void OnAboutClicked(object? sender, RoutedEventArgs e)
    {
        AboutWindow dialog = new(ViewModel?.AppVersion ?? "0.1.0");
        await dialog.ShowDialog(this);
    }

    private async void OnFaqClicked(object? sender, RoutedEventArgs e)
    {
        FaqWindow dialog = new();
        await dialog.ShowDialog(this);
    }

    private async Task ShowErrorAsync(string title, string message)
    {
        ViewModel?.SetErrorStatus($"{title}: {message}");
        ErrorDialogWindow dialog = new(title, message);
        await dialog.ShowDialog(this);
    }

    private void OnConsoleTabClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is not null && sender is Button { Tag: string tab })
        {
            ViewModel.SelectedConsoleTab = tab;
        }
    }

    private void OnGridSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (ViewModel is null)
        {
            return;
        }

        List<int> selectedIds = CatalogGrid.SelectedItems
            .OfType<CatalogRow>()
            .Select(r => r.CopyId)
            .Distinct()
            .ToList();

        ViewModel.UpdateSelectedCopyIds(selectedIds);
    }

    private async void OnGridDoubleTapped(object? sender, TappedEventArgs e)
    {
        if (ViewModel?.SelectedRow is not null)
        {
            await OpenGameEditorAsync(GameEditorMode.EditExisting, ViewModel.SelectedRow);
        }
    }

    private async void OnAddGameClicked(object? sender, RoutedEventArgs e)
    {
        await OpenGameEditorAsync(GameEditorMode.AddNew, null);
    }

    private async void OnScanBarcodeToAddClicked(object? sender, RoutedEventArgs e)
    {
        await ScanBarcodeAndAddGameAsync();
    }

    private async Task ScanBarcodeAndAddGameAsync()
    {
        if (ViewModel is null)
        {
            return;
        }

        var scanner = new BarcodeScanWindow(ViewModel.BarcodeDecoder);
        string? scannedBarcode = await scanner.ShowDialog<string?>(this);
        if (string.IsNullOrWhiteSpace(scannedBarcode))
        {
            return;
        }

        await OpenGameEditorAsync(GameEditorMode.AddNew, null, scannedBarcode);
    }

    private async void OnEditSelectedClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel?.SelectedRow is not null)
        {
            await OpenGameEditorAsync(GameEditorMode.EditExisting, ViewModel.SelectedRow);
        }
    }

    private async void OnAddAnotherCopyClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel?.SelectedRow is not null)
        {
            await OpenGameEditorAsync(GameEditorMode.AddCopyToExisting, ViewModel.SelectedRow);
        }
    }

    private async void OnBatchEditClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is null || !ViewModel.CanBatchEdit)
        {
            return;
        }

        var vm = new BatchEditViewModel(ViewModel.SelectedCopyIds.Count);
        var dialog = new BatchEditWindow { DataContext = vm };
        bool confirmed = await dialog.ShowDialog<bool>(this);
        if (!confirmed)
        {
            return;
        }

        int updated = await ViewModel.CatalogService.BatchUpdateCopiesAsync(ViewModel.SelectedCopyIds, vm.BuildUpdate());
        await ViewModel.RefreshCollectionAsync();
        ViewModel.StatusText = $"Updated {updated} selected copies.";
    }

    private async void OnUploadCoverClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel?.SelectedRow is null)
        {
            return;
        }

        IReadOnlyList<IStorageFile> files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Select Cover Art Image",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("Image Files")
                {
                    Patterns = ["*.png", "*.jpg", "*.jpeg", "*.webp", "*.bmp"]
                }
            ]
        });

        IStorageFile? file = files.Count > 0 ? files[0] : null;
        string? localPath = file?.TryGetLocalPath();
        if (string.IsNullOrWhiteSpace(localPath))
        {
            return;
        }

        try
        {
            await ViewModel.SetCoverArtForSelectedAsync(localPath);
        }
        catch (Exception ex)
        {
            await ShowErrorAsync("Cover Art Upload Failed", ex.Message);
        }
    }

    private async void OnRemoveCoverClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel?.SelectedRow is null)
        {
            return;
        }

        await ViewModel.RemoveCoverArtForSelectedAsync();
    }

    private async void OnDeleteSelectedClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel?.SelectedRow is null)
        {
            return;
        }

        CatalogRow row = ViewModel.SelectedRow;
        var confirmVm = new ConfirmActionViewModel(
            title: "Delete Physical Copy",
            message: $"This permanently removes \"{row.Title}\" ({row.CopyPurpose}) from your local catalog. If this is the only copy of this title, the title entry is removed too.",
            expectedPhrase: row.Title,
            confirmButtonText: "Delete Copy");

        var dialog = new ConfirmActionWindow { DataContext = confirmVm };
        bool confirmed = await dialog.ShowDialog<bool>(this);
        if (!confirmed)
        {
            return;
        }

        await ViewModel.DeleteSelectedCopyAsync();
    }

    private async void OnClearAllClicked(object? sender, RoutedEventArgs e)
    {
        await PromptAndClearCatalogAsync(CatalogClearScope.All);
    }

    private async void OnClearNintendoClicked(object? sender, RoutedEventArgs e)
    {
        await PromptAndClearCatalogAsync(CatalogClearScope.Nintendo);
    }

    private async void OnClearPlayStationClicked(object? sender, RoutedEventArgs e)
    {
        await PromptAndClearCatalogAsync(CatalogClearScope.PlayStation);
    }

    private async void OnClearXboxClicked(object? sender, RoutedEventArgs e)
    {
        await PromptAndClearCatalogAsync(CatalogClearScope.Xbox);
    }

    private async Task PromptAndClearCatalogAsync(CatalogClearScope scope)
    {
        if (ViewModel is null)
        {
            return;
        }

        (string title, string scopeText, int count, string expectedPhrase, string buttonText) = scope switch
        {
            CatalogClearScope.Nintendo => (
                "Clear All Nintendo Games",
                "all Nintendo Switch and Nintendo Switch 2 copies",
                ViewModel.NintendoCopyCount,
                "DELETE NINTENDO",
                "Clear Nintendo"),
            CatalogClearScope.PlayStation => (
                "Clear All PlayStation Games",
                "all PlayStation 4 and PlayStation 5 copies",
                ViewModel.PlayStationCopyCount,
                "DELETE PLAYSTATION",
                "Clear PlayStation"),
            CatalogClearScope.Xbox => (
                "Clear All Xbox Games",
                "all Xbox One and Xbox Series X|S copies",
                ViewModel.XboxCopyCount,
                "DELETE XBOX",
                "Clear Xbox"),
            _ => (
                "Clear Entire Catalog",
                "every game title, physical copy and unused cover art file",
                ViewModel.TotalCopyCount,
                "DELETE ALL",
                "Clear All Games")
        };

        if (count <= 0)
        {
            return;
        }

        var confirmVm = new ConfirmActionViewModel(
            title: title,
            message: $"This permanently deletes {count} {(count == 1 ? "copy" : "copies")} ({scopeText}) from your local SQLite database. Your theme, column widths and app settings are preserved. Create a .qsbackup first if you want a way back.",
            expectedPhrase: expectedPhrase,
            confirmButtonText: buttonText);

        var dialog = new ConfirmActionWindow { DataContext = confirmVm };
        bool confirmed = await dialog.ShowDialog<bool>(this);
        if (!confirmed)
        {
            return;
        }

        try
        {
            await ViewModel.ClearCatalogAsync(scope);
        }
        catch (Exception ex)
        {
            await ShowErrorAsync("Clear Catalog Failed", ex.Message);
        }
    }

    private async void OnBackupClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is null)
        {
            return;
        }

        IStorageFile? file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save QuietShelf Backup",
            SuggestedFileName = $"quietshelf-backup-{DateTime.Now:yyyyMMdd-HHmm}.qsbackup",
            DefaultExtension = "qsbackup",
            FileTypeChoices =
            [
                new FilePickerFileType("QuietShelf Backup") { Patterns = ["*.qsbackup"] }
            ]
        });

        string? localPath = file?.TryGetLocalPath();
        if (string.IsNullOrWhiteSpace(localPath))
        {
            return;
        }

        try
        {
            await ViewModel.BackupService.CreateBackupAsync(localPath);
            ViewModel.StatusText = $"Backup saved to {Path.GetFileName(localPath)}.";
        }
        catch (Exception ex)
        {
            await ShowErrorAsync("Backup Failed", ex.Message);
        }
    }

    private async void OnRestoreClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is null)
        {
            return;
        }

        IReadOnlyList<IStorageFile> files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Select QuietShelf Backup to Restore",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("QuietShelf Backup") { Patterns = ["*.qsbackup"] }
            ]
        });

        string? localPath = files.Count > 0 ? files[0].TryGetLocalPath() : null;
        if (string.IsNullOrWhiteSpace(localPath))
        {
            return;
        }

        var confirmVm = new ConfirmActionViewModel(
            title: "Restore QuietShelf Backup",
            message: $"Restoring \"{Path.GetFileName(localPath)}\" replaces your current database and cover art. An automatic safety backup of your current data will be saved first.",
            expectedPhrase: "RESTORE",
            confirmButtonText: "Restore Backup");

        var dialog = new ConfirmActionWindow { DataContext = confirmVm };
        bool confirmed = await dialog.ShowDialog<bool>(this);
        if (!confirmed)
        {
            return;
        }

        try
        {
            await ViewModel.BackupService.RestoreBackupAsync(localPath);
            await ViewModel.RefreshCollectionAsync();
            ViewModel.StatusText = $"Restored backup from {Path.GetFileName(localPath)}.";
        }
        catch (Exception ex)
        {
            await ShowErrorAsync("Restore Failed", ex.Message);
        }
    }

    private async void OnImportClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is null)
        {
            return;
        }

        IReadOnlyList<IStorageFile> files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Import QuietShelf Catalog",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("Catalog Files") { Patterns = ["*.csv", "*.json", "*.xlsx"] }
            ]
        });

        string? localPath = files.Count > 0 ? files[0].TryGetLocalPath() : null;
        if (string.IsNullOrWhiteSpace(localPath))
        {
            return;
        }

        try
        {
            string ext = Path.GetExtension(localPath).ToUpperInvariant();
            CatalogImportSummary summary = ext switch
            {
                ".CSV" => await ViewModel.TransferService.ImportCsvAsync(localPath),
                ".JSON" => await ViewModel.TransferService.ImportJsonAsync(localPath),
                ".XLSX" => await ViewModel.TransferService.ImportXlsxAsync(localPath),
                _ => throw new NotSupportedException($"Unsupported import format: {ext}")
            };

            await ViewModel.RefreshCollectionAsync();
            ViewModel.StatusText = $"Imported {summary.ImportedCount} copies ({summary.SkippedCount} skipped) from {Path.GetFileName(localPath)}.";
        }
        catch (Exception ex)
        {
            await ShowErrorAsync("Import Failed", ex.Message);
        }
    }

    private async void OnExportCsvClicked(object? sender, RoutedEventArgs e)
    {
        await ExportWithPickerAsync("csv", "CSV File", "*.csv", (rows, path) => ViewModel!.TransferService.ExportCsvAsync(rows, path));
    }

    private async void OnExportJsonClicked(object? sender, RoutedEventArgs e)
    {
        await ExportWithPickerAsync("json", "JSON File", "*.json", (rows, path) => ViewModel!.TransferService.ExportJsonAsync(rows, path));
    }

    private async void OnExportXlsxClicked(object? sender, RoutedEventArgs e)
    {
        await ExportWithPickerAsync("xlsx", "Excel Workbook", "*.xlsx", (rows, path) => ViewModel!.TransferService.ExportXlsxAsync(rows, path));
    }

    private async void OnPrintPdfClicked(object? sender, RoutedEventArgs e)
    {
        await ExportWithPickerAsync("pdf", "PDF Document", "*.pdf", (rows, path) => ViewModel!.PdfService.GenerateCatalogReportAsync(rows, path));
    }

    private async Task ExportWithPickerAsync(
        string extension,
        string fileTypeName,
        string pattern,
        Func<IReadOnlyList<CatalogRow>, string, Task> exporter)
    {
        if (ViewModel is null)
        {
            return;
        }

        IStorageFile? file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = $"Export QuietShelf {fileTypeName}",
            SuggestedFileName = $"quietshelf-catalog-{DateTime.Now:yyyyMMdd}.{extension}",
            DefaultExtension = extension,
            FileTypeChoices =
            [
                new FilePickerFileType(fileTypeName) { Patterns = [pattern] }
            ]
        });

        string? localPath = file?.TryGetLocalPath();
        if (string.IsNullOrWhiteSpace(localPath))
        {
            return;
        }

        try
        {
            List<CatalogRow> rows = ViewModel.FilteredRows.ToList();
            await exporter(rows, localPath);
            ViewModel.StatusText = $"Exported {rows.Count} copies to {Path.GetFileName(localPath)}.";
        }
        catch (Exception ex)
        {
            await ShowErrorAsync("Export Failed", ex.Message);
        }
    }

    private async void OnCheckForUpdatesClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is null || ViewModel.IsCheckingUpdates)
        {
            return;
        }

        if (!ViewModel.AllowNetworkLookups)
        {
            var consentDialog = new NetworkConsentWindow(
                "Enable Network Allowed?",
                "Network access is currently turned off (Offline Only). Enable Network Allowed now to check for newer QuietShelf releases? QuietShelf never downloads or installs updates automatically.",
                "Enable Network & Check");

            bool approved = await consentDialog.ShowDialog<bool>(this);
            if (!approved)
            {
                ViewModel.StatusText = "Network access stayed off. Update check canceled.";
                return;
            }

            ViewModel.AllowNetworkLookups = true;
        }

        if (ViewModel.CheckForUpdatesCommand.CanExecute(null))
        {
            await ViewModel.CheckForUpdatesCommand.ExecuteAsync(null);
        }
    }

    private async void OnUserGuideClicked(object? sender, RoutedEventArgs e)
    {
        var guide = new UserGuideWindow();
        await guide.ShowDialog(this);
    }

    private async Task OpenGameEditorAsync(GameEditorMode mode, CatalogRow? existing, string? initialBarcode = null)
    {
        if (ViewModel is null)
        {
            return;
        }

        var editorVm = new GameEditorViewModel(ViewModel.CatalogService, mode, existing);
        if (!string.IsNullOrWhiteSpace(initialBarcode))
        {
            editorVm.Barcode = initialBarcode;
            await editorVm.CheckDuplicatesAsync();
        }
        var dialog = new GameEditorWindow
        {
            DataContext = editorVm,
            BarcodeDecoder = ViewModel.BarcodeDecoder,
            CoverArtService = ViewModel.CoverArtService,
            ConsentGate = ViewModel.ConsentGate,
            PreservationLookup = ViewModel.PreservationLookup,
            MetadataLookup = ViewModel.MetadataLookup,
            OnEnableNetworkRequested = () => ViewModel.AllowNetworkLookups = true
        };
        dialog.RefreshActionStates();

        bool saved = await dialog.ShowDialog<bool>(this);
        if (!saved)
        {
            return;
        }

        await ViewModel.RefreshCollectionAsync(editorVm.SavedCopyId);
        ViewModel.StatusText = mode switch
        {
            GameEditorMode.EditExisting => $"Saved changes to {editorVm.Title}.",
            GameEditorMode.AddCopyToExisting => $"Added another copy of {editorVm.Title}.",
            _ => $"Added {editorVm.Title} to your shelf."
        };
    }
}
