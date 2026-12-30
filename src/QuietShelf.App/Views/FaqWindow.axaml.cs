using Avalonia.Controls;
using Avalonia.Interactivity;

namespace QuietShelf.App.Views;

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
