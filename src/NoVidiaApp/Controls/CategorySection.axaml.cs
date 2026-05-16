using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using NoVidiaApp.ViewModels;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;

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
    /// Stores the grouped settings by subcategory.
    /// </summary>
    private ObservableCollection<SubcategoryGroupModel> _groupedSettings = [];

    /// <summary>
    /// Tracks whether a grouped settings update is pending.
    /// </summary>
    private bool _updatePending;

    /// <summary>
    /// Identifies the <see cref="ExpandIndicator"/> direct property.
    /// </summary>
    public static readonly DirectProperty<CategorySection, string> ExpandIndicatorProperty =
        AvaloniaProperty.RegisterDirect<CategorySection, string>(
            nameof(ExpandIndicator),
            o => o.ExpandIndicator);

    /// <summary>
    /// Identifies the <see cref="GroupedSettings"/> direct property.
    /// </summary>
    public static readonly DirectProperty<CategorySection, ObservableCollection<SubcategoryGroupModel>> GroupedSettingsProperty =
        AvaloniaProperty.RegisterDirect<CategorySection, ObservableCollection<SubcategoryGroupModel>>(
            nameof(GroupedSettings),
            o => o.GroupedSettings);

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
    /// Gets the settings grouped by subcategory.
    /// </summary>
    public ObservableCollection<SubcategoryGroupModel> GroupedSettings
    {
        get => _groupedSettings;
        private set => SetAndRaise(GroupedSettingsProperty, ref _groupedSettings, value);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CategorySection"/> control.
    /// </summary>
    public CategorySection()
    {
        InitializeComponent();
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);

        // Unsubscribe to prevent memory leaks
        if (Settings is INotifyCollectionChanged collection)
        {
            collection.CollectionChanged -= OnSettingsCollectionChanged;
        }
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
        else if (change.Property == SettingsProperty)
        {
            // Unsubscribe from old collection
            if (change.OldValue is INotifyCollectionChanged oldCollection)
            {
                oldCollection.CollectionChanged -= OnSettingsCollectionChanged;
            }

            // Subscribe to new collection
            if (change.NewValue is INotifyCollectionChanged newCollection)
            {
                newCollection.CollectionChanged += OnSettingsCollectionChanged;
            }

            UpdateGroupedSettings();
        }
    }

    /// <summary>
    /// Handles collection changed events from the Settings collection.
    /// Uses debouncing to avoid redundant updates when many items are added.
    /// </summary>
    private void OnSettingsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (_updatePending) return;

        _updatePending = true;
        Dispatcher.UIThread.Post(() =>
        {
            UpdateGroupedSettings();
            _updatePending = false;
        }, DispatcherPriority.Background);
    }

    /// <summary>
    /// Groups settings by subcategory and updates the GroupedSettings collection.
    /// </summary>
    private void UpdateGroupedSettings()
    {
        var newGroups = new ObservableCollection<SubcategoryGroupModel>();

        if (Settings is IEnumerable<SettingItemViewModel> settings)
        {
            var groups = settings
                .GroupBy(s => s.Subcategory ?? string.Empty)
                .OrderBy(g => string.IsNullOrEmpty(g.Key) ? 1 : 0) // Subcategorized items first
                .ThenBy(g => g.Key);

            foreach (var group in groups)
            {
                newGroups.Add(new SubcategoryGroupModel
                {
                    Title = string.IsNullOrEmpty(group.Key) ? null : group.Key,
                    Settings = new ObservableCollection<SettingItemViewModel>(group)
                });
            }
        }

        GroupedSettings = newGroups;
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
