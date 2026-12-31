using Avalonia.Controls;
using Avalonia.Interactivity;

namespace QuietShelf.App.Views;

/// <summary>
/// Modal prompt shown when a user initiates an online lookup or update check while offline.
/// </summary>
public sealed partial class NetworkConsentWindow : Window
{
    public NetworkConsentWindow()
    {
        InitializeComponent();
    }

    public NetworkConsentWindow(string title, string body, string approveLabel)
        : this()
    {
        Title = title;
        HeaderText.Text = title;
        BodyText.Text = body;
        ApproveButton.Content = approveLabel;
    }

    private void OnApproveClicked(object? sender, RoutedEventArgs e)
    {
        Close(true);
    }

    private void OnCancelClicked(object? sender, RoutedEventArgs e)
    {
        Close(false);
    }
}
