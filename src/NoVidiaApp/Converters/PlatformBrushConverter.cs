using System;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace NoVidiaApp.Converters;

/// <summary>
/// Maps a detected-library platform name (Steam, Epic, GOG) to its brand-coloured brush.
/// Returns a neutral surface brush for unknown / null values.
/// </summary>
public sealed class PlatformBrushConverter : IValueConverter
{
    public static readonly PlatformBrushConverter Instance = new();

    private static readonly SolidColorBrush SteamBrush = new(Color.Parse("#1B2838"));
    private static readonly SolidColorBrush EpicBrush = new(Color.Parse("#2F2F2F"));
    private static readonly SolidColorBrush GogBrush = new(Color.Parse("#86328A"));
    private static readonly SolidColorBrush UnknownBrush = new(Color.Parse("#2A2A2A"));

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value switch
        {
            string s when s.Equals("Steam", StringComparison.OrdinalIgnoreCase) => SteamBrush,
            string s when s.Equals("Epic", StringComparison.OrdinalIgnoreCase) => EpicBrush,
            string s when s.Equals("GOG", StringComparison.OrdinalIgnoreCase) => GogBrush,
            _ => UnknownBrush,
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotImplementedException();
}
