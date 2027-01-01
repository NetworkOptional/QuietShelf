using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using QuietShelf.Core.Interfaces;
using QuietShelf.Core.Validation;

namespace QuietShelf.App.Views;

/// <summary>
/// Fast, auto-focused barcode prompt designed for plug-and-play USB/Bluetooth HID barcode scanners
/// (which type UPC/EAN digits followed by Enter) plus temporary local barcode image decoding.
/// </summary>
public sealed partial class BarcodeScanWindow : Window
{
    private readonly IBarcodeDecoder _barcodeDecoder;

    public BarcodeScanWindow()
        : this(null!)
    {
    }

    public BarcodeScanWindow(IBarcodeDecoder barcodeDecoder)
    {
        _barcodeDecoder = barcodeDecoder;
        InitializeComponent();
        Opened += OnWindowOpened;
    }

    private void OnWindowOpened(object? sender, EventArgs e)
    {
        Dispatcher.UIThread.Post(() => BarcodeInput.Focus(), DispatcherPriority.Input);
    }

    private void OnBarcodeTextChanged(object? sender, TextChangedEventArgs e)
    {
        UpdateValidationState();
    }

    private void OnBarcodeKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Return)
        {
            e.Handled = true;
            TryAcceptCurrentBarcode();
        }
    }

    private void OnContinueClicked(object? sender, RoutedEventArgs e)
    {
        TryAcceptCurrentBarcode();
    }

    private void OnCancelClicked(object? sender, RoutedEventArgs e)
    {
        Close(null);
    }

    private async void OnScanImageClicked(object? sender, RoutedEventArgs e)
    {
        if (!StorageProvider.CanOpen)
        {
            ValidationLabel.Text = "File picker is unavailable on this desktop session.";
            return;
        }

        IReadOnlyList<IStorageFile> files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Select Temporary Barcode Photo (Photo Is Never Saved)",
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
            string? decoded = await _barcodeDecoder.DecodeFromImageAsync(localPath);
            if (string.IsNullOrWhiteSpace(decoded))
            {
                ValidationLabel.Text = "No UPC/EAN barcode was detected in that photo. Try a sharper close-up or scan with a USB scanner.";
                BarcodeInput.Focus();
                return;
            }

            BarcodeInput.Text = decoded;
            UpdateValidationState();
            TryAcceptCurrentBarcode();
        }
        catch (Exception ex)
        {
            ValidationLabel.Text = $"Could not decode barcode image: {ex.Message}";
            BarcodeInput.Focus();
        }
    }

    private void UpdateValidationState()
    {
        string raw = BarcodeInput.Text?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(raw))
        {
            ContinueButton.IsEnabled = false;
            ToolTip.SetTip(ContinueButton, "Scan or enter a valid 8, 12 or 13 digit UPC/EAN barcode first.");
            ValidationLabel.Text = "Waiting for USB/Bluetooth barcode scanner input...";
            return;
        }

        BarcodeValidationResult result = BarcodeValidator.Validate(raw);
        if (result.IsValid)
        {
            ContinueButton.IsEnabled = true;
            ToolTip.SetTip(ContinueButton, $"Open Add Game pre-filled with {result.Normalized}.");
            ValidationLabel.Text = $"Valid {result.Format} barcode ({result.Normalized}). Press Enter or click Continue to Add Game.";
        }
        else
        {
            ContinueButton.IsEnabled = false;
            ToolTip.SetTip(ContinueButton, result.Error ?? "Enter a valid 8, 12 or 13 digit UPC/EAN barcode.");
            ValidationLabel.Text = result.Error ?? "Invalid barcode. Check digits and rescan.";
        }
    }

    private void TryAcceptCurrentBarcode()
    {
        string raw = BarcodeInput.Text?.Trim() ?? string.Empty;
        BarcodeValidationResult result = BarcodeValidator.Validate(raw);
        if (result.IsValid)
        {
            Close(result.Normalized);
            return;
        }

        UpdateValidationState();
        BarcodeInput.SelectAll();
        BarcodeInput.Focus();
    }
}
