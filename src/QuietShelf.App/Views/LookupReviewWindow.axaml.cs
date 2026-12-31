using Avalonia.Controls;
using Avalonia.Interactivity;

namespace QuietShelf.App.Views;

/// <summary>
/// Modal dialog allowing the user to approve or uncheck individual online lookup proposals before saving.
/// </summary>
public sealed partial class LookupReviewWindow : Window
{
    public LookupReviewWindow()
    {
        InitializeComponent();
    }

    private void OnApplyClicked(object? sender, RoutedEventArgs e)
    {
        Close(true);
    }

    private void OnCancelClicked(object? sender, RoutedEventArgs e)
    {
        Close(false);
    }
}
