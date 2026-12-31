using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using QuietShelf.Core.Enums;

namespace QuietShelf.App.Converters;

/// <summary>
/// Avalonia value converter mapping PreservationStatus values to semantic badge colors (green, red, amber or gray).
/// </summary>
public sealed class PreservationBrushConverter : IValueConverter
{
    public static readonly PreservationBrushConverter PositiveGood = new(invert: false);
    public static readonly PreservationBrushConverter RequirementBad = new(invert: true);

    private static readonly SolidColorBrush GreenBrush = new(Color.Parse("#238636"));
    private static readonly SolidColorBrush AmberBrush = new(Color.Parse("#9e6a03"));
    private static readonly SolidColorBrush RedBrush = new(Color.Parse("#da3633"));
    private static readonly SolidColorBrush GrayBrush = new(Color.Parse("#6e7681"));

    private readonly bool _invert;

    public PreservationBrushConverter(bool invert = false)
    {
        _invert = invert;
    }

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not PreservationStatus status)
        {
            return GrayBrush;
        }

        return status switch
        {
            PreservationStatus.Yes => _invert ? RedBrush : GreenBrush,
            PreservationStatus.No => _invert ? GreenBrush : RedBrush,
            PreservationStatus.Partial => AmberBrush,
            _ => GrayBrush
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
