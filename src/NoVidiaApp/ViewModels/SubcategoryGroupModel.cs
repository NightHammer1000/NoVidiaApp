using System.Collections.ObjectModel;

namespace NoVidiaApp.ViewModels;

/// <summary>
/// Model for a group of settings under a subcategory.
/// </summary>
public sealed class SubcategoryGroupModel
{
    /// <summary>
    /// Gets or sets the subcategory title (null for ungrouped settings).
    /// </summary>
    public string? Title { get; init; }

    /// <summary>
    /// Gets or sets the settings in this subcategory.
    /// </summary>
    public ObservableCollection<SettingItemViewModel> Settings { get; init; } = [];
}
