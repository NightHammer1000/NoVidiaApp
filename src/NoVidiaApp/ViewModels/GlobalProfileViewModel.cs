using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NoVidiaApp.Core.Models;
using NoVidiaApp.Core.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

namespace NoVidiaApp.ViewModels;

/// <summary>
/// ViewModel for the Global Profile view.
/// Manages settings grouped by category with change tracking.
/// </summary>
/// <param name="profileService">The NVIDIA profile service for driver interaction.</param>
/// <param name="metaService">The settings metadata service for UI descriptions.</param>
/// <param name="dlssIndicatorService">The service for managing the on-screen DLSS indicator.</param>
public partial class GlobalProfileViewModel(
    INvidiaProfileService profileService,
    ISettingsMetaService metaService,
    IDlssIndicatorService dlssIndicatorService) : ViewModelBase
{
    /// <summary>
    /// Service for interacting with NVIDIA driver profiles.
    /// </summary>
    private readonly INvidiaProfileService _profileService = profileService;

    /// <summary>
    /// Service for retrieving metadata about driver settings.
    /// </summary>
    private readonly ISettingsMetaService _metaService = metaService;

    /// <summary>
    /// Service for controlling the NVIDIA DLSS on-screen indicator.
    /// </summary>
    private readonly IDlssIndicatorService _dlssIndicatorService = dlssIndicatorService;

    /// <summary>
    /// The currently loaded profile details.
    /// </summary>
    private ProfileDetails? _profile;

    /// <summary>
    /// Gets or sets a value indicating whether the profile is currently loading from the driver.
    /// </summary>
    [ObservableProperty]
    private bool _isLoading;

    /// <summary>
    /// Gets or sets the current error message, if any, from profile operations.
    /// </summary>
    [ObservableProperty]
    private string? _errorMessage;

    /// <summary>
    /// Gets or sets a value indicating whether there are unsaved changes in the UI.
    /// </summary>
    [ObservableProperty]
    private bool _hasUnsavedChanges;

    /// <summary>
    /// Gets or sets the number of settings that have been modified from their driver values.
    /// </summary>
    [ObservableProperty]
    private int _modifiedSettingsCount;

    /// <summary>
    /// Gets or sets a value indicating whether the DLSS on-screen indicator is enabled.
    /// </summary>
    [ObservableProperty]
    private bool _dlssIndicatorEnabled;

    /// <summary>
    /// Handles changes to the <see cref="DlssIndicatorEnabled"/> property to update the driver state.
    /// </summary>
    /// <param name="value">The new value for the DLSS indicator state.</param>
    partial void OnDlssIndicatorEnabledChanged(bool value)
    {
        if (value)
            _dlssIndicatorService.Enable();
        else
            _dlssIndicatorService.Disable();
    }

    /// <summary>
    /// Performance category settings.
    /// </summary>
    public ObservableCollection<SettingItemViewModel> PerformanceSettings { get; } = [];

    /// <summary>
    /// Quality category settings.
    /// </summary>
    public ObservableCollection<SettingItemViewModel> QualitySettings { get; } = [];

    /// <summary>
    /// Display category settings.
    /// </summary>
    public ObservableCollection<SettingItemViewModel> DisplaySettings { get; } = [];

    /// <summary>
    /// DLSS category settings.
    /// </summary>
    public ObservableCollection<SettingItemViewModel> DlssSettings { get; } = [];

    /// <summary>
    /// VR category settings.
    /// </summary>
    public ObservableCollection<SettingItemViewModel> VrSettings { get; } = [];

    /// <summary>
    /// All settings across all categories.
    /// </summary>
    public IEnumerable<SettingItemViewModel> AllSettings =>
        PerformanceSettings
            .Concat(QualitySettings)
            .Concat(DisplaySettings)
            .Concat(DlssSettings)
            .Concat(VrSettings);

    /// <summary>
    /// Loads the global profile from the driver asynchronously.
    /// </summary>
    /// <returns>A task that represents the loading operation.</returns>
    public async Task LoadProfileAsync()
    {
        System.Diagnostics.Debug.WriteLine($"GlobalProfileViewModel.LoadProfileAsync: Starting, IsAvailable={_profileService.IsAvailable}");
        
        if (!_profileService.IsAvailable)
        {
            ErrorMessage = "NVIDIA driver not available";
            System.Diagnostics.Debug.WriteLine("GlobalProfileViewModel: NVIDIA driver not available");
            return;
        }

        try
        {
            IsLoading = true;
            ErrorMessage = null;

            System.Diagnostics.Debug.WriteLine("GlobalProfileViewModel: Getting global profile summary...");
            var summary = await _profileService.GetGlobalProfileSummaryAsync();
            System.Diagnostics.Debug.WriteLine($"GlobalProfileViewModel: Got summary: {summary.Name}");
            
            _profile = await _profileService.GetProfileDetailsAsync(summary.Name);
            System.Diagnostics.Debug.WriteLine($"GlobalProfileViewModel: Got profile details, settings count: {_profile?.Settings.Count ?? 0}");
            
            PopulateSettings();
            System.Diagnostics.Debug.WriteLine($"GlobalProfileViewModel: After PopulateSettings - Performance={PerformanceSettings.Count}, Quality={QualitySettings.Count}, Display={DisplaySettings.Count}, DLSS={DlssSettings.Count}");
            
            // Load DLSS Indicator state from registry
            DlssIndicatorEnabled = _dlssIndicatorService.IsEnabled;
            
            UpdateChangeTracking();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"GlobalProfileViewModel: Error - {ex}");
            ErrorMessage = $"Failed to load profile: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>
    /// Organizes profile settings into their respective UI categories.
    /// </summary>
    private void PopulateSettings()
    {
        PerformanceSettings.Clear();
        QualitySettings.Clear();
        DisplaySettings.Clear();
        DlssSettings.Clear();
        VrSettings.Clear();

        if (_profile is null) return;

        foreach (var state in _profile.Settings)
        {
            var vm = new SettingItemViewModel(state, OnSettingChanged);

            var targetCollection = state.Definition.Category switch
            {
                SettingCategory.Performance => PerformanceSettings,
                SettingCategory.Quality => QualitySettings,
                SettingCategory.Display => DisplaySettings,
                SettingCategory.Dlss => DlssSettings,
                SettingCategory.Vr => VrSettings,
                _ => PerformanceSettings
            };

            targetCollection.Add(vm);
        }
    }

    /// <summary>
    /// Handles change notifications from individual setting items to update profile-level change tracking.
    /// </summary>
    /// <param name="setting">The setting item that changed.</param>
    private void OnSettingChanged(SettingItemViewModel setting)
    {
        UpdateChangeTracking();
    }

    /// <summary>
    /// Scans all settings to update the <see cref="HasUnsavedChanges"/> and <see cref="ModifiedSettingsCount"/> properties.
    /// </summary>
    private void UpdateChangeTracking()
    {
        var pendingChanges = AllSettings.Where(s => s.HasPendingChanges).ToList();
        HasUnsavedChanges = pendingChanges.Count > 0;
        ModifiedSettingsCount = AllSettings.Count(s => s.IsModified);
    }

    /// <summary>
    /// Saves all pending changes to the driver.
    /// </summary>
    [RelayCommand]
    public async Task ApplyChangesAsync()
    {
        if (_profile is null) return;

        try
        {
            foreach (var setting in AllSettings.Where(s => s.HasPendingChanges))
            {
                await _profileService.SetSettingAsync(_profile.Name, setting.Definition.Id, setting.CurrentValue);
                setting.MarkAsSaved();
            }

            await _profileService.SaveChangesAsync();
            UpdateChangeTracking();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Failed to save changes: {ex.Message}";
        }
    }

    /// <summary>
    /// Resets all settings in the current profile to their driver default values.
    /// </summary>
    [RelayCommand]
    public async Task ResetToDefaultsAsync()
    {
        if (_profile is null) return;

        try
        {
            IsLoading = true;
            ErrorMessage = null;

            // Call the driver to restore all settings to defaults
            await _profileService.RestoreProfileDefaultsAsync(_profile.Name);
            await _profileService.SaveChangesAsync();

            // Reload the profile to reflect the reset values
            await LoadProfileAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Failed to reset to defaults: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>
    /// Restores ALL NVIDIA driver settings across ALL profiles to factory defaults.
    /// This is a destructive operation that cannot be undone.
    /// </summary>
    [RelayCommand]
    public async Task RestoreFactoryDefaultsAsync()
    {
        try
        {
            IsLoading = true;
            ErrorMessage = null;

            // Call the driver to restore ALL settings to factory defaults
            await _profileService.RestoreAllDefaultsAsync();
            await _profileService.SaveChangesAsync();

            // Reload the profile to reflect the reset values
            await LoadProfileAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Failed to restore factory defaults: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>
    /// Reverts all pending changes without saving.
    /// </summary>
    [RelayCommand]
    public void RevertChanges()
    {
        foreach (var setting in AllSettings.Where(s => s.HasPendingChanges))
        {
            setting.RevertChanges();
        }
        UpdateChangeTracking();
    }

    /// <summary>
    /// Refreshes settings from the driver.
    /// </summary>
    [RelayCommand]
    public async Task RefreshAsync()
    {
        await _profileService.RefreshAsync();
        await LoadProfileAsync();
    }
}
