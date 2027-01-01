using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using QuietShelf.App.ViewModels;
using QuietShelf.Core.Interfaces;
using QuietShelf.Core.Validation;

namespace QuietShelf.App.Views;

/// <summary>
/// Code-behind for the Add/Edit Game dialog managing temporary barcode image decoding, consent-gated online lookups
/// and local cover art downloads.
/// </summary>
public sealed partial class GameEditorWindow : Window
{
    public GameEditorWindow()
    {
        InitializeComponent();
    }

    public IBarcodeDecoder? BarcodeDecoder { get; set; }

    public ICoverArtService? CoverArtService { get; set; }

    public INetworkConsentGate? ConsentGate { get; set; }

    public IPreservationLookupProvider? PreservationLookup { get; set; }

    public IGameMetadataProvider? MetadataLookup { get; set; }

    public Action? OnEnableNetworkRequested { get; set; }

    private GameEditorViewModel? ViewModel => DataContext as GameEditorViewModel;

    public void RefreshActionStates()
    {
        bool networkOn = ConsentGate?.IsGlobalNetworkEnabled == true;
        bool editable = ViewModel?.IsTitleEditable == true;
        LookupOnlineButton.IsEnabled = editable;
        ToolTip.SetTip(
            LookupOnlineButton,
            !editable
                ? "Online lookup edits shared title fields. Edit the title entry to run a lookup."
                : networkOn
                    ? "Query UPCitemdb, Wikipedia/Wikidata and DoesItPlay.org and review proposed fields before applying."
                    : "Network access is currently off. Click to prompt before enabling Network Allowed for this lookup.");
    }

    private async void OnDuplicateFieldLostFocus(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is not null)
        {
            await ViewModel.CheckDuplicatesAsync();
        }
    }

    private async void OnBarcodeKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Enter or Key.Return) || ViewModel is null)
        {
            return;
        }

        // Plug-and-play USB/Bluetooth HID barcode scanners send Enter after the digits;
        // consume Enter here so it validates and checks duplicates instead of prematurely submitting the form.
        e.Handled = true;
        BarcodeValidationResult validation = BarcodeValidator.Validate(ViewModel.Barcode);
        if (validation.IsValid && !string.IsNullOrWhiteSpace(validation.Normalized))
        {
            ViewModel.Barcode = validation.Normalized;
            await ViewModel.CheckDuplicatesAsync();
            LookupStatusText.Text = $"Scanned {validation.Format} barcode {validation.Normalized}. Click Lookup Online (Review) or enter details.";
        }
        else if (!string.IsNullOrWhiteSpace(ViewModel.Barcode))
        {
            LookupStatusText.Text = validation.Error ?? "Invalid UPC/EAN barcode. Check digits and rescan.";
        }
    }

    private async void OnDecodeBarcodeImageClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is null || BarcodeDecoder is null)
        {
            return;
        }

        IReadOnlyList<IStorageFile> files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Select Temporary Barcode Image",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("Image Files")
                {
                    Patterns = ["*.png", "*.jpg", "*.jpeg", "*.webp", "*.bmp"]
                }
            ]
        });

        string? localPath = files.Count > 0 ? files[0].TryGetLocalPath() : null;
        if (string.IsNullOrWhiteSpace(localPath))
        {
            return;
        }

        try
        {
            string? decoded = await BarcodeDecoder.DecodeFromImageAsync(localPath);
            if (string.IsNullOrWhiteSpace(decoded))
            {
                LookupStatusText.Text = "No UPC or EAN barcode was detected in that image.";
                return;
            }

            ViewModel.Barcode = decoded;
            await ViewModel.CheckDuplicatesAsync();
            LookupStatusText.Text = $"Decoded barcode {decoded} (temporary image not saved).";
        }
        catch (Exception ex)
        {
            LookupStatusText.Text = $"Barcode decode failed: {ex.Message}";
        }
    }

    private async void OnLookupOnlineClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is null || ConsentGate is null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(ViewModel.Title) && string.IsNullOrWhiteSpace(ViewModel.Barcode))
        {
            LookupStatusText.Text = "Enter a Title or Barcode first before running an online lookup.";
            return;
        }

        if (!ConsentGate.IsGlobalNetworkEnabled)
        {
            var consentDialog = new NetworkConsentWindow(
                "Enable Network Allowed?",
                "Network access is currently turned off (Offline Only). Enable Network Allowed now to query UPCitemdb, Wikipedia/Wikidata and DoesItPlay.org and review results before saving?",
                "Enable Network & Lookup");

            bool approved = await consentDialog.ShowDialog<bool>(this);
            if (!approved)
            {
                LookupStatusText.Text = "Network access stayed off. Lookup canceled.";
                return;
            }

            if (OnEnableNetworkRequested is not null)
            {
                OnEnableNetworkRequested();
            }
            else
            {
                ConsentGate.SetGlobalNetworkEnabled(true);
                ConsentGate.SetScopeAllowed(NetworkFeatureScope.DoesItPlayLookup, true);
                ConsentGate.SetScopeAllowed(NetworkFeatureScope.MetadataLookup, true);
            }
        }

        LookupOnlineButton.IsEnabled = false;
        LookupStatusText.Text = "Looking up open preservation and metadata records...";

        try
        {
            PreservationLookupResult? preservation = null;
            GameMetadataLookupResult? metadata = null;

            if (MetadataLookup is not null)
            {
                try
                {
                    metadata = await MetadataLookup.LookupByBarcodeOrTitleAsync(ViewModel.Barcode, ViewModel.Title, ViewModel.Platform);
                }
                catch (HttpRequestException)
                {
                    // Graceful fallback if metadata endpoint is unreachable.
                }
            }

            string effectiveTitle = !string.IsNullOrWhiteSpace(ViewModel.Title)
                ? ViewModel.Title
                : metadata?.Title ?? string.Empty;
            QuietShelf.Core.Enums.GamePlatform effectivePlatform = metadata?.Platform ?? ViewModel.Platform;

            if (PreservationLookup is not null && !string.IsNullOrWhiteSpace(effectiveTitle))
            {
                try
                {
                    preservation = await PreservationLookup.LookupAsync(effectiveTitle, effectivePlatform);
                }
                catch (HttpRequestException)
                {
                    // Graceful fallback if DoesItPlay is unreachable.
                }
            }

            var reviewVm = new LookupReviewViewModel(
                string.IsNullOrWhiteSpace(ViewModel.Title) ? ViewModel.Barcode : ViewModel.Title,
                preservation,
                metadata,
                ViewModel);

            var reviewDialog = new LookupReviewWindow { DataContext = reviewVm };
            bool applied = await reviewDialog.ShowDialog<bool>(this);
            if (applied)
            {
                int count = reviewVm.ApplyApprovedTo(ViewModel);
                bool coverImported = false;
                if (reviewVm.ApprovedCoverImageUrl is not null && CoverArtService is not null)
                {
                    LookupStatusText.Text = "Downloading and sanitizing approved cover art...";
                    coverImported = await TryImportRemoteCoverArtAsync(reviewVm.ApprovedCoverImageUrl);
                    if (coverImported)
                    {
                        count++;
                    }
                }

                LookupStatusText.Text = coverImported
                    ? $"Applied {count} reviewed field(s) including local cover art. Click Save to persist."
                    : $"Applied {count} reviewed field(s). Click Save to persist.";
            }
            else
            {
                LookupStatusText.Text = "Online lookup review canceled. No fields were changed.";
            }
        }
        catch (Exception ex)
        {
            LookupStatusText.Text = $"Lookup failed: {ex.Message}";
        }
        finally
        {
            RefreshActionStates();
        }
    }

    private async Task<bool> TryImportRemoteCoverArtAsync(Uri imageUri)
    {
        if (ViewModel is null || ConsentGate is null || CoverArtService is null)
        {
            return false;
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, imageUri);
            request.Headers.UserAgent.ParseAdd("QuietShelf/0.1.0 (+https://networkoptional.com)");

            var context = new NetworkRequestContext(
                NetworkFeatureScope.MetadataLookup,
                imageUri,
                "Download user-approved cover art image");

            using HttpResponseMessage response = await ConsentGate.SendAsync(request, context);
            if (!response.IsSuccessStatusCode)
            {
                return false;
            }

            byte[] bytes = await response.Content.ReadAsByteArrayAsync();
            string savedFile = await CoverArtService.ImportCoverArtBytesAsync(bytes);
            ViewModel.CoverArtFileName = savedFile;
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private async void OnSaveClicked(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is null)
        {
            Close(false);
            return;
        }

        bool saved = await ViewModel.SaveAsync();
        if (saved)
        {
            Close(true);
        }
    }

    private void OnCancelClicked(object? sender, RoutedEventArgs e)
    {
        Close(false);
    }
}
