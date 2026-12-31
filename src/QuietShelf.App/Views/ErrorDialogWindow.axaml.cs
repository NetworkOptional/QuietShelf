using Avalonia.Controls;
using Avalonia.Interactivity;

namespace QuietShelf.App.Views;

/// <summary>
/// Themed modal error dialog shown when file operations (Import, Export, Backup, Restore, Cover Art or PDF) fail.
/// </summary>
public sealed partial class ErrorDialogWindow : Window
{
    public ErrorDialogWindow()
        : this("Operation Failed", "An unexpected error occurred.")
    {
    }

    public ErrorDialogWindow(string title, string message)
    {
        InitializeComponent();
        Title = title;
        TitleTextBlock.Text = title;
        MessageTextBlock.Text = message;
    }

    private void OnOkClicked(object? sender, RoutedEventArgs e)
    {
        Close();
    }
}
