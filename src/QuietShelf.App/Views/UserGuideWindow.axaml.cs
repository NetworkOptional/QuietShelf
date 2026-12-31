using Avalonia.Controls;
using Avalonia.Interactivity;

namespace QuietShelf.App.Views;

/// <summary>
/// Offline in-app User Guide window accessible from Help -> User Guide or F1.
/// </summary>
public sealed partial class UserGuideWindow : Window
{
    public UserGuideWindow()
    {
        InitializeComponent();
    }

    private void OnCloseClicked(object? sender, RoutedEventArgs e)
    {
        Close();
    }
}
