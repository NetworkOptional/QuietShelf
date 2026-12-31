using Avalonia.Controls;
using Avalonia.Interactivity;

namespace QuietShelf.App.Views;

/// <summary>
/// Modal typed-confirmation dialog used to guard destructive actions.
/// </summary>
public sealed partial class ConfirmActionWindow : Window
{
    public ConfirmActionWindow()
    {
        InitializeComponent();
    }

    private void OnConfirmClicked(object? sender, RoutedEventArgs e)
    {
        Close(true);
    }

    private void OnCancelClicked(object? sender, RoutedEventArgs e)
    {
        Close(false);
    }
}
