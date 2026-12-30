using Avalonia.Controls;
using Avalonia.Interactivity;

namespace QuietShelf.App.Views;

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
