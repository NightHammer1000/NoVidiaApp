using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using NoVidiaApp.Core.Services;
using NoVidiaApp.Core.Models;

namespace NoVidiaApp.ViewModels;

/// <summary>
/// ViewModel for the Game Profiles view.
/// Supports virtualization for displaying 5000+ profiles efficiently.
/// </summary>
/// <param name="profileService">The NVIDIA profile service for driver interaction.</param>
/// <param name="gameScanner">The service used to detect installed games.</param>
/// <param name="logger">The logger instance for this ViewModel.</param>
public partial class GameProfilesViewModel(
    INvidiaProfileService profileService,
    GameScannerService gameScanner,
    ILogger<GameProfilesViewModel> logger) : ViewModelBase, IDisposable
{
    private readonly INvidiaProfileService _profileService = profileService;
    private readonly GameScannerService _gameScanner = gameScanner;
    private readonly ILogger<GameProfilesViewModel> _logger = logger;

    /// <summary>
    /// Set of profile names that have been added manually during the current session.
    /// </summary>
    private readonly HashSet<string> _manuallyAddedProfiles = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Token source for cancelling ongoing search operations.
    /// </summary>
    private CancellationTokenSource? _searchCts;

    /// <summary>
    /// Token source for cancelling ongoing profile detail loading.
    /// </summary>
    private CancellationTokenSource? _loadDetailsCts;

    /// <summary>
    /// Tracks whether the object has been disposed.
    /// </summary>
    private bool _disposed;

    /// <summary>
    /// Gets or sets the collection of visible profile summaries.
    /// </summary>
    [ObservableProperty]
    private ObservableCollection<ProfileSummary> _profiles = [];

    /// <summary>
    /// Gets or sets the currently selected profile summary.
    /// </summary>
    [ObservableProperty]
    private ProfileSummary? _selectedProfile;

    /// <summary>
    /// Gets or sets the full details for the currently selected profile.
    /// </summary>
    [ObservableProperty]
    private ProfileDetails? _selectedProfileDetails;

    /// <summary>
    /// Settings for the selected profile wrapped in ViewModels.
    /// </summary>
    public ObservableCollection<SettingItemViewModel> Settings { get; } = [];

    /// <summary>
    /// Performance category settings for the selected profile.
    /// </summary>
    public ObservableCollection<SettingItemViewModel> PerformanceSettings { get; } = [];

    /// <summary>
    /// Quality category settings for the selected profile.
    /// </summary>
    public ObservableCollection<SettingItemViewModel> QualitySettings { get; } = [];

    /// <summary>
    /// Display category settings for the selected profile.
    /// </summary>
    public ObservableCollection<SettingItemViewModel> DisplaySettings { get; } = [];

    /// <summary>
    /// DLSS category settings for the selected profile.
    /// </summary>
    public ObservableCollection<SettingItemViewModel> DlssSettings { get; } = [];

    /// <summary>
    /// VR category settings for the selected profile.
    /// </summary>
    public ObservableCollection<SettingItemViewModel> VrSettings { get; } = [];

    /// <summary>
    /// Gets or sets the search text used to filter the profiles list.
    /// </summary>
    [ObservableProperty]
    private string _searchText = string.Empty;

    /// <summary>
    /// Gets or sets the name for a new game profile to be created.
    /// </summary>
    [ObservableProperty]
    private string _newGameName = string.Empty;

    /// <summary>
    /// Gets or sets the executable path for a new game profile.
    /// </summary>
    [ObservableProperty]
    private string _newGameExePath = string.Empty;

    /// <summary>
    /// Gets or sets a value indicating whether profile summaries are currently loading.
    /// </summary>
    [ObservableProperty]
    private bool _isLoading;

    /// <summary>
    /// Gets or sets a value indicating whether there are unsaved setting changes for the selected game profile.
    /// </summary>
    [ObservableProperty]
    private bool _hasUnsavedChanges;

    /// <summary>
    /// Gets or sets a value indicating whether profile details are currently loading.
    /// </summary>
    [ObservableProperty]
    private bool _isLoadingDetails;

    /// <summary>
    /// Gets or sets the current error message, if any.
    /// </summary>
    [ObservableProperty]
    private string? _errorMessage;

    /// <summary>
    /// Gets or sets the total number of profiles available in the driver.
    /// </summary>
    [ObservableProperty]
    private int _totalProfileCount;

    /// <summary>
    /// Gets or sets the number of profiles currently displayed after filtering.
    /// </summary>
    [ObservableProperty]
    private int _filteredProfileCount;

    /// <summary>
    /// Gets or sets an error message specifically for the "Add Game" operation.
    /// </summary>
    [ObservableProperty]
    private string? _addGameErrorMessage;

    partial void OnNewGameExePathChanged(string value)
    {
        // Auto-derive a sensible profile name from the exe filename when name is empty.
        if (!string.IsNullOrWhiteSpace(value) && string.IsNullOrWhiteSpace(NewGameName))
        {
            try
            {
                NewGameName = Path.GetFileNameWithoutExtension(value);
            }
            catch
            {
                // Ignore path parsing failures - user can type name manually.
            }
        }
    }

    /// <summary>
    /// Internal cache of all profile summaries.
    /// </summary>
    private IReadOnlyList<ProfileSummary> _allProfiles = new List<ProfileSummary>();

    /// <summary>
    /// Filtered profiles for UI binding. Updates when SearchText changes.
    /// </summary>
    public IEnumerable<ProfileSummary> FilteredProfiles =>
        string.IsNullOrWhiteSpace(SearchText)
            ? Profiles
            : Profiles.Where(p => p.Name.Contains(SearchText, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Loads all profile summaries from the driver asynchronously.
    /// </summary>
    public async Task LoadProfilesAsync()
    {
        if (!_profileService.IsAvailable)
        {
            ErrorMessage = "NVIDIA driver not available";
            return;
        }

        try
        {
            IsLoading = true;
            ErrorMessage = null;

            _allProfiles = await _profileService.GetProfileSummariesAsync();
            var detectedGames = await _gameScanner.ScanAllAsync();
            var existingProfileNames = _allProfiles.Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

            // Auto-create driver profiles for detected games that don't yet have one
            // so they appear in the list without the user having to "add" them.
            var created = false;
            foreach (var game in detectedGames.Where(g => !string.IsNullOrWhiteSpace(g.ExecutablePath)))
            {
                if (existingProfileNames.Contains(game.Name)) continue;

                try
                {
                    await _profileService.CreateProfileAsync(game.Name, game.ExecutablePath!);
                    existingProfileNames.Add(game.Name);
                    created = true;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Could not auto-create profile for detected game '{Name}'", game.Name);
                }
            }

            if (created)
            {
                await _profileService.SaveChangesAsync();
                _allProfiles = await _profileService.GetProfileSummariesAsync();
            }

            var platformByName = detectedGames
                .GroupBy(g => g.Name, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First().Platform, StringComparer.OrdinalIgnoreCase);

            // Filter out global profile and populate collection
            Profiles.Clear();
            foreach (var profile in _allProfiles.Where(p => !p.IsGlobal))
            {
                // Only show detected games or manually added ones
                if (platformByName.TryGetValue(profile.Name, out var platform))
                {
                    Profiles.Add(profile with { Platform = platform });
                }
                else if (_manuallyAddedProfiles.Contains(profile.Name))
                {
                    Profiles.Add(profile);
                }
            }

            TotalProfileCount = _allProfiles.Count;
            FilteredProfileCount = Profiles.Count;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load profiles");
            ErrorMessage = $"Failed to load profiles: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>
    /// Creates a new game profile with the specified name and executable path.
    /// </summary>
    [RelayCommand]
    public async Task AddGameAsync()
    {
        AddGameErrorMessage = null;

        if (string.IsNullOrWhiteSpace(NewGameExePath))
        {
            AddGameErrorMessage = "Pick a detected game or browse for the game's .exe.";
            return;
        }

        if (!File.Exists(NewGameExePath))
        {
            AddGameErrorMessage = "Executable not found at that path.";
            return;
        }

        if (!NewGameExePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            AddGameErrorMessage = "File must be a Windows executable (.exe).";
            return;
        }

        if (string.IsNullOrWhiteSpace(NewGameName))
        {
            NewGameName = Path.GetFileNameWithoutExtension(NewGameExePath);
        }

        try
        {
            IsLoading = true;
            await _profileService.CreateProfileAsync(NewGameName, NewGameExePath);
            _manuallyAddedProfiles.Add(NewGameName);

            await LoadProfilesAsync();

            var profile = Profiles.FirstOrDefault(p => p.Name.Equals(NewGameName, StringComparison.OrdinalIgnoreCase));
            if (profile != null)
            {
                SelectedProfile = profile;
            }

            NewGameName = string.Empty;
            NewGameExePath = string.Empty;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create profile '{ProfileName}'", NewGameName);
            ErrorMessage = $"Failed to create profile: {ex.Message}";
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>
    /// Handles profile selection - loads full details on demand.
    /// </summary>
    partial void OnSelectedProfileChanged(ProfileSummary? value)
    {
        var cancellationTokenSource = ReplaceCancellationTokenSource(ref _loadDetailsCts);

        if (value is null)
        {
            SelectedProfileDetails = null;
            return;
        }

        _ = LoadProfileDetailsAsync(value.Name, cancellationTokenSource.Token);
    }

    private static CancellationTokenSource ReplaceCancellationTokenSource(ref CancellationTokenSource? cancellationTokenSource)
    {
        var previousTokenSource = cancellationTokenSource;
        var newTokenSource = new CancellationTokenSource();
        cancellationTokenSource = newTokenSource;

        previousTokenSource?.Cancel();
        previousTokenSource?.Dispose();

        return newTokenSource;
    }

    /// <summary>
    /// Loads the full profile details for the selected profile.
    /// </summary>
    private async Task LoadProfileDetailsAsync(string profileName, CancellationToken ct = default)
    {
        try
        {
            IsLoadingDetails = true;
            var details = await _profileService.GetProfileDetailsAsync(profileName, ct);

            if (!ct.IsCancellationRequested)
            {
                SelectedProfileDetails = details;

                Settings.Clear();
                PerformanceSettings.Clear();
                QualitySettings.Clear();
                DisplaySettings.Clear();
                DlssSettings.Clear();
                VrSettings.Clear();
                HasUnsavedChanges = false;

                if (details != null)
                {
                    foreach (var state in details.Settings.OrderBy(s => s.Definition.Category).ThenBy(s => s.Definition.Name))
                    {
                        var vm = new SettingItemViewModel(state, OnSettingChanged);
                        Settings.Add(vm);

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
            }
        }
        catch (OperationCanceledException)
        {
            // Selection changed, ignore
        }
        catch (Exception ex)
        {
            if (!ct.IsCancellationRequested)
            {
                ErrorMessage = $"Failed to load profile details: {ex.Message}";
                _logger.LogError(ex, "Failed to load profile details for '{ProfileName}'", profileName);
                SelectedProfileDetails = null;
            }
        }
        finally
        {
            if (!ct.IsCancellationRequested)
            {
                IsLoadingDetails = false;
            }
        }
    }

    /// <summary>
    /// Handles search text changes with debounced filtering.
    /// </summary>
    partial void OnSearchTextChanged(string value)
    {
        var cancellationTokenSource = ReplaceCancellationTokenSource(ref _searchCts);
        _ = PerformSearchAsync(value, cancellationTokenSource.Token);
    }

    private async Task PerformSearchAsync(string searchText, CancellationToken ct)
    {
        try
        {
            await Task.Delay(150, ct);

            if (ct.IsCancellationRequested)
                return;

            Profiles.Clear();

            var filtered = string.IsNullOrWhiteSpace(searchText)
                ? _allProfiles.Where(p => !p.IsGlobal)
                : _allProfiles.Where(p => !p.IsGlobal &&
                    p.Name.Contains(searchText, StringComparison.OrdinalIgnoreCase));

            foreach (var profile in filtered)
            {
                if (ct.IsCancellationRequested)
                    return;

                Profiles.Add(profile);
            }

            FilteredProfileCount = Profiles.Count;
            OnPropertyChanged(nameof(FilteredProfiles));
        }
        catch (OperationCanceledException)
        {
            // Search was cancelled, ignore
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error performing search for '{SearchText}'", searchText);
        }
    }

    /// <summary>
    /// Refreshes all profiles from the driver.
    /// </summary>
    [RelayCommand]
    public async Task RefreshAsync()
    {
        await _profileService.RefreshAsync();
        await LoadProfilesAsync();
    }

    /// <summary>
    /// Clears the current search filter.
    /// </summary>
    [RelayCommand]
    public void ClearSearch()
    {
        SearchText = string.Empty;
    }

    private void OnSettingChanged(SettingItemViewModel setting)
    {
        UpdateChangeTracking();
    }

    private void UpdateChangeTracking()
    {
        HasUnsavedChanges = Settings.Any(s => s.HasPendingChanges);
    }

    /// <summary>
    /// Saves all pending changes for the selected game profile to the driver.
    /// </summary>
    public async Task ApplyChangesAsync()
    {
        if (SelectedProfileDetails is null) return;

        try
        {
            foreach (var setting in Settings.Where(s => s.HasPendingChanges))
            {
                await _profileService.SetSettingAsync(SelectedProfileDetails.Name, setting.Definition.Id, setting.CurrentValue);
                setting.MarkAsSaved();
            }

            await _profileService.SaveChangesAsync();
            UpdateChangeTracking();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to apply game profile changes");
            ErrorMessage = $"Failed to save changes: {ex.Message}";
        }
    }

    /// <summary>
    /// Reverts all pending changes for the selected game profile without saving.
    /// </summary>
    public void RevertChanges()
    {
        foreach (var setting in Settings.Where(s => s.HasPendingChanges))
        {
            setting.RevertChanges();
        }
        UpdateChangeTracking();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _searchCts?.Cancel();
        _searchCts?.Dispose();
        _searchCts = null;

        _loadDetailsCts?.Cancel();
        _loadDetailsCts?.Dispose();
        _loadDetailsCts = null;

        GC.SuppressFinalize(this);
    }
}
