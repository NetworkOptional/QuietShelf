using Avalonia.Controls;
using Avalonia.Interactivity;

namespace QuietShelf.App.Views;

/// <summary>
/// Offline in-app FAQ window accessible from Help -> FAQ.
/// </summary>
public sealed partial class FaqWindow : Window
{
    public FaqWindow()
    {
        InitializeComponent();
    }

    private void OnCloseClicked(object? sender, RoutedEventArgs e)
    {
        Close();
    }
}
