using System;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace NoVidiaApp.Converters;

/// <summary>
/// A value converter that maps the current navigation index to a background brush.
/// It returns a highlighted brush if the index matches the parameter, and a transparent brush otherwise.
/// This is used to provide visual feedback for the selected navigation item.
/// </summary>
public class NavIndexToBrushConverter : IValueConverter
{
    /// <summary>
    /// Gets a shared instance of the converter.
    /// </summary>
    public static readonly NavIndexToBrushConverter Instance = new();

    /// <summary>
    /// The brush used for the selected navigation item background.
    /// </summary>
    private static readonly SolidColorBrush SelectedBrush = new(Color.Parse("#252525"));

    /// <summary>
    /// The brush used for unselected navigation items (transparent).
    /// </summary>
    private static readonly SolidColorBrush UnselectedBrush = new(Colors.Transparent);

    /// <summary>
    /// Converts a navigation index into the appropriate selection brush.
    /// </summary>
    /// <param name="value">The current navigation index.</param>
    /// <param name="targetType">The target binding type.</param>
    /// <param name="parameter">The index to match against.</param>
    /// <param name="culture">The culture used in the converter.</param>
    /// <returns>The selected or unselected brush based on the index match.</returns>
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is int index && parameter is string paramStr && int.TryParse(paramStr, out var targetIndex))
        {
            return index == targetIndex ? SelectedBrush : UnselectedBrush;
        }
        return UnselectedBrush;
    }

    /// <summary>
    /// Not supported for this converter.
    /// </summary>
    /// <param name="value">The value produced by the binding target.</param>
    /// <param name="targetType">The target binding type.</param>
    /// <param name="parameter">The converter parameter.</param>
    /// <param name="culture">The culture used in the converter.</param>
    /// <returns>Does not return a value.</returns>
    /// <exception cref="NotImplementedException">Always thrown for convert-back operations.</exception>
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
