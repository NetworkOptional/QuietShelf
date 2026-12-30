using Avalonia.Controls;
using Avalonia.Interactivity;

namespace QuietShelf.App.Views;

public sealed partial class BatchEditWindow : Window
{
    public BatchEditWindow()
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
