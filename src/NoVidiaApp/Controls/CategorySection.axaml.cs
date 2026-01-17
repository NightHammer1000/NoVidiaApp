using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using System.Collections;

namespace NoVidiaApp.Controls;

/// <summary>
/// Displays a collapsible section that groups setting cards under a single header.
/// </summary>
/// <remarks>
/// The section exposes styled properties for title, expansion state, settings content,
/// and optional additional content for custom header actions.
/// </remarks>
public partial class CategorySection : UserControl
{
    /// <summary>
    /// Identifies the <see cref="Title"/> styled property.
    /// </summary>
    public static readonly StyledProperty<string> TitleProperty =
        AvaloniaProperty.Register<CategorySection, string>(nameof(Title), string.Empty);

    /// <summary>
    /// Identifies the <see cref="IsExpanded"/> styled property.
    /// </summary>
    public static readonly StyledProperty<bool> IsExpandedProperty =
        AvaloniaProperty.Register<CategorySection, bool>(nameof(IsExpanded), true);

    /// <summary>
    /// Identifies the <see cref="Settings"/> styled property.
    /// </summary>
    public static readonly StyledProperty<IEnumerable?> SettingsProperty =
        AvaloniaProperty.Register<CategorySection, IEnumerable?>(nameof(Settings));

    /// <summary>
    /// Identifies the <see cref="AccentBrush"/> styled property.
    /// </summary>
    public static readonly StyledProperty<IBrush?> AccentBrushProperty =
        AvaloniaProperty.Register<CategorySection, IBrush?>(nameof(AccentBrush));

    /// <summary>
    /// Identifies the <see cref="AdditionalContent"/> styled property.
    /// </summary>
    public static readonly StyledProperty<object?> AdditionalContentProperty =
        AvaloniaProperty.Register<CategorySection, object?>(nameof(AdditionalContent));

    /// <summary>
    /// Stores the character representation of the current expansion state.
    /// </summary>
    private string _expandIndicator = "^";

    /// <summary>
    /// Identifies the <see cref="ExpandIndicator"/> direct property.
    /// </summary>
    public static readonly DirectProperty<CategorySection, string> ExpandIndicatorProperty =
        AvaloniaProperty.RegisterDirect<CategorySection, string>(
            nameof(ExpandIndicator),
            o => o.ExpandIndicator);

    /// <summary>
    /// Gets or sets the title displayed in the section header.
    /// </summary>
    public string Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    /// <summary>
    /// Gets or sets a value indicating whether the section content is visible.
    /// </summary>
    public bool IsExpanded
    {
        get => GetValue(IsExpandedProperty);
        set => SetValue(IsExpandedProperty, value);
    }

    /// <summary>
    /// Gets or sets the settings collection presented within the section.
    /// </summary>
    public IEnumerable? Settings
    {
        get => GetValue(SettingsProperty);
        set => SetValue(SettingsProperty, value);
    }

    /// <summary>
    /// Gets or sets the accent brush used for the section header styling.
    /// </summary>
    public IBrush? AccentBrush
    {
        get => GetValue(AccentBrushProperty);
        set => SetValue(AccentBrushProperty, value);
    }

    /// <summary>
    /// Gets or sets additional header content, such as badges or buttons.
    /// </summary>
    public object? AdditionalContent
    {
        get => GetValue(AdditionalContentProperty);
        set => SetValue(AdditionalContentProperty, value);
    }

    /// <summary>
    /// Gets the indicator glyph that represents the current expansion state.
    /// </summary>
    public string ExpandIndicator
    {
        get => _expandIndicator;
        private set => SetAndRaise(ExpandIndicatorProperty, ref _expandIndicator, value);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CategorySection"/> control.
    /// </summary>
    public CategorySection()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Updates the expand indicator when relevant styled properties change.
    /// </summary>
    /// <param name="change">Details about the property change.</param>
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        
        if (change.Property == IsExpandedProperty)
        {
            ExpandIndicator = IsExpanded ? "^" : "v";
        }
    }

    /// <summary>
    /// Handles header clicks by toggling the expansion state.
    /// </summary>
    /// <param name="sender">The event source.</param>
    /// <param name="e">The routed event data.</param>
    private void OnHeaderClick(object? sender, RoutedEventArgs e)
    {
        IsExpanded = !IsExpanded;
    }
}
