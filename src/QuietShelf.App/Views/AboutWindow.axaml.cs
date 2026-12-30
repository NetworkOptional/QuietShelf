using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace QuietShelf.App.Views;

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
        RuntimeText.Text = $"Runtime: {RuntimeInformation.FrameworkDescription} ({RuntimeInformation.ProcessArchitecture})";
        OsText.Text = $"Platform: {RuntimeInformation.OSDescription}";
    }

    private void OnCloseClicked(object? sender, RoutedEventArgs e)
    {
        Close();
    }
}
