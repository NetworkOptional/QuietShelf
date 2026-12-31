using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;
using QuietShelf.Core.Enums;

namespace QuietShelf.App.Theming;

/// <summary>
/// Applies Avalonia dynamic brush and font-size resources across all open windows for the 8 color themes
/// and 3 selectable text sizes.
/// </summary>
public static class ThemePaletteManager
{
    public static IReadOnlyList<string> ThemeNames { get; } =
    [
        "System",
        "Light",
        "Dark",
        "CRT Amber",
        "Arcade Midnight",
        "Cartridge Slate",
        "Forest Shelf",
        "Crimson Collector"
    ];

    public static IReadOnlyList<string> FontSizeNames { get; } =
    [
        "Text: Small",
        "Text: Medium",
        "Text: Large"
    ];

    public static void ApplyFontSize(string? fontSizeName)
    {
        Application? app = Application.Current;
        if (app is null)
        {
            return;
        }

        double size = fontSizeName switch
        {
            "Text: Small" => 12.5,
            "Text: Large" => 16.5,
            _ => 14.5
        };

        app.Resources["QsBaseFontSize"] = size;
        app.Resources["ControlContentThemeFontSize"] = size;
    }

    public static AppThemeMode ParseThemeMode(string? name) => name switch
    {
        "Light" => AppThemeMode.Light,
        "Dark" => AppThemeMode.Dark,
        "CRT Amber" => AppThemeMode.CrtAmber,
        "Arcade Midnight" => AppThemeMode.ArcadeMidnight,
        "Cartridge Slate" => AppThemeMode.CartridgeSlate,
        "Forest Shelf" => AppThemeMode.ForestShelf,
        "Crimson Collector" => AppThemeMode.CrimsonCollector,
        _ => AppThemeMode.System
    };

    public static string ToDisplayName(AppThemeMode mode) => mode switch
    {
        AppThemeMode.Light => "Light",
        AppThemeMode.Dark => "Dark",
        AppThemeMode.CrtAmber => "CRT Amber",
        AppThemeMode.ArcadeMidnight => "Arcade Midnight",
        AppThemeMode.CartridgeSlate => "Cartridge Slate",
        AppThemeMode.ForestShelf => "Forest Shelf",
        AppThemeMode.CrimsonCollector => "Crimson Collector",
        _ => "System"
    };

    public static void Apply(string? themeName)
    {
        Application? app = Application.Current;
        if (app is null)
        {
            return;
        }

        AppThemeMode mode = ParseThemeMode(themeName);
        switch (mode)
        {
            case AppThemeMode.Light:
                app.RequestedThemeVariant = ThemeVariant.Light;
                SetBrushes(app, "#F3F4F6", "#FFFFFF", "#FFFFFF", "#D1D5DB", "#2563EB", "#0F172A");
                break;

            case AppThemeMode.Dark:
                app.RequestedThemeVariant = ThemeVariant.Dark;
                SetBrushes(app, "#111318", "#181C24", "#161920", "#2D3340", "#3B82F6", "#F8FAFC");
                break;

            case AppThemeMode.CrtAmber:
                app.RequestedThemeVariant = ThemeVariant.Dark;
                SetBrushes(app, "#14110D", "#221C14", "#1B1610", "#5C431B", "#F59E0B", "#FEF3C7");
                break;

            case AppThemeMode.ArcadeMidnight:
                app.RequestedThemeVariant = ThemeVariant.Dark;
                SetBrushes(app, "#0C1020", "#17203D", "#121930", "#2C3E70", "#38BDF8", "#F1F5F9");
                break;

            case AppThemeMode.CartridgeSlate:
                app.RequestedThemeVariant = ThemeVariant.Light;
                SetBrushes(app, "#E4E2DD", "#F3F1EC", "#F8F7F4", "#B8B2A6", "#4F46E5", "#1C1917");
                break;

            case AppThemeMode.ForestShelf:
                app.RequestedThemeVariant = ThemeVariant.Dark;
                SetBrushes(app, "#0D1713", "#162921", "#12211B", "#26523F", "#10B981", "#ECFDF5");
                break;

            case AppThemeMode.CrimsonCollector:
                app.RequestedThemeVariant = ThemeVariant.Dark;
                SetBrushes(app, "#170F12", "#29181E", "#201318", "#5E2B39", "#F43F5E", "#FFF1F2");
                break;

            default:
                app.RequestedThemeVariant = ThemeVariant.Default;
                bool isDark = app.ActualThemeVariant == ThemeVariant.Dark;
                if (isDark)
                {
                    SetBrushes(app, "#111318", "#181C24", "#161920", "#2D3340", "#3B82F6", "#F8FAFC");
                }
                else
                {
                    SetBrushes(app, "#F3F4F6", "#FFFFFF", "#FFFFFF", "#D1D5DB", "#2563EB", "#0F172A");
                }

                break;
        }
    }

    private static void SetBrushes(
        Application app,
        string windowBg,
        string headerBg,
        string panelBg,
        string panelBorder,
        string accent,
        string headerFg)
    {
        app.Resources["QsWindowBackground"] = new SolidColorBrush(Color.Parse(windowBg));
        app.Resources["QsHeaderBackground"] = new SolidColorBrush(Color.Parse(headerBg));
        app.Resources["QsPanelBackground"] = new SolidColorBrush(Color.Parse(panelBg));
        app.Resources["QsPanelBorder"] = new SolidColorBrush(Color.Parse(panelBorder));
        app.Resources["QsAccentBrush"] = new SolidColorBrush(Color.Parse(accent));
        app.Resources["QsHeaderForeground"] = new SolidColorBrush(Color.Parse(headerFg));
    }
}
