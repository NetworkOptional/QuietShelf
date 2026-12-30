using Avalonia.Controls;
using Avalonia.Interactivity;
using QuietShelf.App.ViewModels;

namespace QuietShelf.App.Views;

public sealed partial class GameEditorWindow : Window
{
    public GameEditorWindow()
    {
        InitializeComponent();
    }

    private GameEditorViewModel? ViewModel => DataContext as GameEditorViewModel;

    private async void OnDuplicateFieldLostFocus(object? sender, RoutedEventArgs e)
    {
        if (ViewModel is not null)
        {
            await ViewModel.CheckDuplicatesAsync();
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
