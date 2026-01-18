using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using NoVidiaApp.Core.Models;

namespace NoVidiaApp.ViewModels;

/// <summary>
/// ViewModel wrapper for a single setting in the UI.
/// Provides change tracking and two-way binding support.
/// </summary>
public partial class SettingItemViewModel : ObservableObject
{
    /// <summary>
    /// The underlying state from the core layer.
    /// </summary>
    private readonly SettingState _state;

    /// <summary>
    /// Callback triggered when the setting's value changes.
    /// </summary>
    private readonly Action<SettingItemViewModel>? _onChanged;

    /// <summary>
    /// The value corresponding to the "On" or "Enabled" state for boolean settings.
    /// </summary>
    private readonly SettingValue? _onValue;

    /// <summary>
    /// The value corresponding to the "Off" or "Disabled" state for boolean settings.
    /// </summary>
    private readonly SettingValue? _offValue;

    /// <summary>
    /// Cached flag indicating if this setting behaves as a boolean toggle.
    /// </summary>
    private readonly bool _isBooleanSetting;

    /// <summary>
    /// The value currently persisted in the driver database.
    /// </summary>
    private uint _committedValue;

    /// <summary>
    /// Gets or sets the currently selected value from the available options.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsModified))]
    [NotifyPropertyChangedFor(nameof(HasPendingChanges))]
    [NotifyPropertyChangedFor(nameof(CurrentValue))]
    [NotifyPropertyChangedFor(nameof(IsChecked))]
    private SettingValue? _selectedValue;

    /// <summary>
    /// Initializes a new instance of the <see cref="SettingItemViewModel"/> class.
    /// </summary>
    /// <param name="state">The initial state of the setting.</param>
    /// <param name="onChanged">Optional callback for when the value changes in the UI.</param>
    public SettingItemViewModel(SettingState state, Action<SettingItemViewModel>? onChanged = null)
    {
        _state = state;
        _onChanged = onChanged;

        _isBooleanSetting = Definition.Values.Count == 2 && (
            (Definition.Values.Any(v => v.Value == 0) && Definition.Values.Any(v => v.Value == 1)) ||
            (Definition.Values.Any(v => IsOffName(v.Name)) && Definition.Values.Any(v => IsOnName(v.Name)))
        );

        if (_isBooleanSetting)
        {
            _offValue = Definition.Values.FirstOrDefault(v => v.Value == 0)
                     ?? Definition.Values.First(v => IsOffName(v.Name));

            _onValue = Definition.Values.FirstOrDefault(v => v.Value == 1)
                    ?? Definition.Values.First(v => IsOnName(v.Name));
        }

        // Initialize selected value from current state
        _committedValue = state.CurrentValue;
        _selectedValue = Definition.Values.FirstOrDefault(v => v.Value == _committedValue);
    }

    /// <summary>
    /// Determines if a setting value name corresponds to an "Off" or "Disabled" state.
    /// </summary>
    /// <param name="name">The setting value name.</param>
    /// <returns><c>true</c> if the name implies a disabled state; otherwise, <c>false</c>.</returns>
    private static bool IsOffName(string name) =>
        name.Equals("Off", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("Disabled", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Determines if a setting value name corresponds to an "On" or "Enabled" state.
    /// </summary>
    /// <param name="name">The setting value name.</param>
    /// <returns><c>true</c> if the name implies an enabled state; otherwise, <c>false</c>.</returns>
    private static bool IsOnName(string name) =>
        name.Equals("On", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("Enabled", StringComparison.OrdinalIgnoreCase) ||
        name.StartsWith("On (", StringComparison.OrdinalIgnoreCase); // Handle "On (Fast Sync)" etc.

    /// <summary>
    /// The setting definition with metadata.
    /// </summary>
    public SettingDefinition Definition => _state.Definition;

    /// <summary>
    /// User-friendly setting name.
    /// </summary>
    public string Name => Definition.Name;

    /// <summary>
    /// Description of what the setting does.
    /// </summary>
    public string Description => Definition.Description;

    /// <summary>
    /// Available value options for this setting.
    /// </summary>
    public IReadOnlyList<SettingValue> ValueOptions => Definition.Values;

    /// <summary>
    /// The setting's category.
    /// </summary>
    public SettingCategory Category => Definition.Category;

    /// <summary>
    /// The setting's subcategory for visual grouping.
    /// </summary>
    public string? Subcategory => Definition.Subcategory;

    /// <summary>
    /// Whether this is an advanced setting.
    /// </summary>
    public bool IsAdvanced => Definition.IsAdvanced;

    /// <summary>
    /// Whether this setting is a simple On/Off toggle.
    /// </summary>
    public bool IsBooleanSetting => _isBooleanSetting;

    /// <summary>
    /// Current boolean value for On/Off settings.
    /// </summary>
    public bool IsChecked
    {
        get => _isBooleanSetting && SelectedValue?.Value == _onValue?.Value;
        set
        {
            if (!_isBooleanSetting)
            {
                return;
            }

            var target = value ? _onValue : _offValue;
            if (target is not null && !Equals(SelectedValue, target))
            {
                SelectedValue = target;
            }
        }
    }

    /// <summary>
    /// The current value as uint.
    /// </summary>
    public uint CurrentValue => SelectedValue?.Value ?? _committedValue;

    /// <summary>
    /// The default value.
    /// </summary>
    public uint DefaultValue => _state.DefaultValue;

    /// <summary>
    /// Whether the setting has been modified from default.
    /// </summary>
    public bool IsModified => CurrentValue != DefaultValue;

    /// <summary>
    /// Whether there are pending changes (different from what's saved in driver).
    /// </summary>
    public bool HasPendingChanges => CurrentValue != _committedValue;

    /// <summary>
    /// Handles changes to the <see cref="SelectedValue"/> property to trigger external callbacks.
    /// </summary>
    /// <param name="value">The newly selected setting value.</param>
    partial void OnSelectedValueChanged(SettingValue? value)
    {
        _onChanged?.Invoke(this);
    }

    /// <summary>
    /// Resets this setting to its default value.
    /// </summary>
    public void ResetToDefault()
    {
        SelectedValue = Definition.Values.FirstOrDefault(v => v.Value == DefaultValue);
    }

    /// <summary>
    /// Reverts pending changes back to the current driver value.
    /// </summary>
    public void RevertChanges()
    {
        SelectedValue = Definition.Values.FirstOrDefault(v => v.Value == _committedValue);
    }

    /// <summary>
    /// Updates the underlying state after saving to driver.
    /// </summary>
    public void MarkAsSaved()
    {
        _committedValue = CurrentValue;
        OnPropertyChanged(nameof(HasPendingChanges));
        OnPropertyChanged(nameof(IsModified));
    }
}
