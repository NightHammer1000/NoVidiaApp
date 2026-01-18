using Avalonia;
using Avalonia.Controls;
using System.Collections;

namespace NoVidiaApp.Controls;

/// <summary>
/// Displays a group of settings under an optional subcategory header.
/// </summary>
public partial class SubcategoryGroup : UserControl
{
    /// <summary>
    /// Identifies the <see cref="Title"/> styled property.
    /// </summary>
    public static readonly StyledProperty<string?> TitleProperty =
        AvaloniaProperty.Register<SubcategoryGroup, string?>(nameof(Title));

    /// <summary>
    /// Identifies the <see cref="Settings"/> styled property.
    /// </summary>
    public static readonly StyledProperty<IEnumerable?> SettingsProperty =
        AvaloniaProperty.Register<SubcategoryGroup, IEnumerable?>(nameof(Settings));

    /// <summary>
    /// Gets or sets the subcategory title displayed as a header.
    /// </summary>
    public string? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    /// <summary>
    /// Gets or sets the settings collection to display.
    /// </summary>
    public IEnumerable? Settings
    {
        get => GetValue(SettingsProperty);
        set => SetValue(SettingsProperty, value);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SubcategoryGroup"/> control.
    /// </summary>
    public SubcategoryGroup()
    {
        InitializeComponent();
    }
}
