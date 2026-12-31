using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace QuietShelf.App.Views;

/// <summary>
/// Displays QuietShelf version, runtime/OS environment, GPL-3.0-or-later license, project background and Case File links.
/// </summary>
public sealed partial class AboutWindow : Window
{
    public AboutWindow()
        : this("0.1.0")
    {
    }

    public AboutWindow(string appVersion)
    {
        InitializeComponent();
        VersionText.Text = $"Version {appVersion} (Pre-release)";
        RuntimeText.Text = $"{RuntimeInformation.FrameworkDescription} ({RuntimeInformation.ProcessArchitecture})";
        OsText.Text = RuntimeInformation.OSDescription;
    }

    private void OnCloseClicked(object? sender, RoutedEventArgs e)
    {
        Close();
    }
}
