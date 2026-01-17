using Avalonia;
using Avalonia.Controls;
using NoVidiaApp.Core.Models;
using System.Collections.Generic;

namespace NoVidiaApp.Controls;

/// <summary>
/// Displays a single setting with name, description, and value selection UI.
/// </summary>
/// <remarks>
/// The control supports both boolean toggles and list-based setting values.
/// </remarks>
public partial class SettingCard : UserControl
{
    /// <summary>
    /// Identifies the <see cref="SettingName"/> styled property.
    /// </summary>
    public static readonly StyledProperty<string> SettingNameProperty =
        AvaloniaProperty.Register<SettingCard, string>(nameof(SettingName), string.Empty);

    /// <summary>
    /// Identifies the <see cref="Description"/> styled property.
    /// </summary>
    public static readonly StyledProperty<string> DescriptionProperty =
        AvaloniaProperty.Register<SettingCard, string>(nameof(Description), string.Empty);

    /// <summary>
    /// Identifies the <see cref="ValueOptions"/> styled property.
    /// </summary>
    public static readonly StyledProperty<IReadOnlyList<SettingValue>?> ValueOptionsProperty =
        AvaloniaProperty.Register<SettingCard, IReadOnlyList<SettingValue>?>(nameof(ValueOptions));

    /// <summary>
    /// Identifies the <see cref="SelectedValue"/> styled property.
    /// </summary>
    public static readonly StyledProperty<SettingValue?> SelectedValueProperty =
        AvaloniaProperty.Register<SettingCard, SettingValue?>(nameof(SelectedValue));

    /// <summary>
    /// Identifies the <see cref="IsModified"/> styled property.
    /// </summary>
    public static readonly StyledProperty<bool> IsModifiedProperty =
        AvaloniaProperty.Register<SettingCard, bool>(nameof(IsModified));

    /// <summary>
    /// Identifies the <see cref="IsBooleanSetting"/> styled property.
    /// </summary>
    public static readonly StyledProperty<bool> IsBooleanSettingProperty =
        AvaloniaProperty.Register<SettingCard, bool>(nameof(IsBooleanSetting));

    /// <summary>
    /// Identifies the <see cref="IsChecked"/> styled property.
    /// </summary>
    public static readonly StyledProperty<bool> IsCheckedProperty =
        AvaloniaProperty.Register<SettingCard, bool>(nameof(IsChecked));

    /// <summary>
    /// Gets or sets the display name for the setting.
    /// </summary>
    public string SettingName
    {
        get => GetValue(SettingNameProperty);
        set => SetValue(SettingNameProperty, value);
    }

    /// <summary>
    /// Gets or sets the descriptive text shown below the setting name.
    /// </summary>
    public string Description
    {
        get => GetValue(DescriptionProperty);
        set => SetValue(DescriptionProperty, value);
    }

    /// <summary>
    /// Gets or sets the selectable values for list-based settings.
    /// </summary>
    public IReadOnlyList<SettingValue>? ValueOptions
    {
        get => GetValue(ValueOptionsProperty);
        set => SetValue(ValueOptionsProperty, value);
    }

    /// <summary>
    /// Gets or sets the currently selected value.
    /// </summary>
    public SettingValue? SelectedValue
    {
        get => GetValue(SelectedValueProperty);
        set => SetValue(SelectedValueProperty, value);
    }

    /// <summary>
    /// Gets or sets a value indicating whether the setting differs from the profile default.
    /// </summary>
    public bool IsModified
    {
        get => GetValue(IsModifiedProperty);
        set => SetValue(IsModifiedProperty, value);
    }

    /// <summary>
    /// Gets or sets a value indicating whether the setting is rendered as a toggle.
    /// </summary>
    public bool IsBooleanSetting
    {
        get => GetValue(IsBooleanSettingProperty);
        set => SetValue(IsBooleanSettingProperty, value);
    }

    /// <summary>
    /// Gets or sets the toggle state for boolean settings.
    /// </summary>
    public bool IsChecked
    {
        get => GetValue(IsCheckedProperty);
        set => SetValue(IsCheckedProperty, value);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SettingCard"/> control.
    /// </summary>
    public SettingCard()
    {
        InitializeComponent();
    }
}
