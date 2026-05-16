using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Avalonia.Data.Converters;

namespace NoVidiaApp.Converters;

/// <summary>
/// Converts simple HTML content (like Nvidia release notes) to plain text.
/// Handles &lt;br&gt;, &lt;li&gt;, and basic stripping of other tags.
/// </summary>
public partial class HtmlToTextConverter : IValueConverter
{
    [GeneratedRegex("<br\\s*/?>", RegexOptions.IgnoreCase)]
    private static partial Regex BrTagRegex();

    [GeneratedRegex("<li>", RegexOptions.IgnoreCase)]
    private static partial Regex LiTagRegex();

    [GeneratedRegex("<[^>]+>", RegexOptions.IgnoreCase)]
    private static partial Regex HtmlTagRegex();

    [GeneratedRegex("&nbsp;", RegexOptions.IgnoreCase)]
    private static partial Regex NbspRegex();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string html || string.IsNullOrWhiteSpace(html))
        {
            return null;
        }

        // 1. Replace <br> with newlines
        var text = BrTagRegex().Replace(html, Environment.NewLine);

        // 2. Replace <li> with bullet point newlines
        text = LiTagRegex().Replace(text, Environment.NewLine + "• ");

        // 3. Strip all other HTML tags
        text = HtmlTagRegex().Replace(text, string.Empty);

        // 4. Decode HTML entities (e.g., &gt;, &amp;)
        text = System.Net.WebUtility.HtmlDecode(text);

        // 5. Replace &nbsp; with space (HtmlDecode handles this, but just in case)
        text = NbspRegex().Replace(text, " ");

        return text.Trim();
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
