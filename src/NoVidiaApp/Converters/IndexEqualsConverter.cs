using System;
using System.Globalization;
using Avalonia.Data.Converters;

namespace NoVidiaApp.Converters;

/// <summary>
/// A value converter that compares an integer value against a target index provided as a parameter.
/// Returns <c>true</c> if the values match, making it ideal for toggle buttons or selection highlights.
/// </summary>
public class IndexEqualsConverter : IValueConverter
{
    /// <summary>
    /// Gets a shared instance of the converter.
    /// </summary>
    public static readonly IndexEqualsConverter Instance = new();

    /// <summary>
    /// Converts an index into a boolean indicating whether it matches the parameter.
    /// </summary>
    /// <param name="value">The current index value.</param>
    /// <param name="targetType">The target binding type.</param>
    /// <param name="parameter">The expected index value.</param>
    /// <param name="culture">The culture used in the converter.</param>
    /// <returns><c>true</c> when the index matches; otherwise, <c>false</c>.</returns>
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is int index && parameter is string paramStr && int.TryParse(paramStr, out var targetIndex))
        {
            return index == targetIndex;
        }
        return false;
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
