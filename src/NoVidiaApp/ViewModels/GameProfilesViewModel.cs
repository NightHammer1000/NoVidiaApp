using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using NoVidiaApp.Core.Models;
using NoVidiaApp.Core.Services;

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
    /// <summary>
    /// Service for interacting with NVIDIA driver profiles.
    /// </summary>
    private readonly INvidiaProfileService _profileService = profileService;

    /// <summary>
    /// Service for scanning the system for installed games.
    /// </summary>
    private readonly GameScannerService _gameScanner = gameScanner;

    /// <summary>
    /// Logger for recording operations and errors.
    /// </summary>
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
        var detectedProfileNames = detectedGames.Select(g => g.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Filter out global profile and populate collection
        Profiles.Clear();
        foreach (var profile in _allProfiles.Where(p => !p.IsGlobal))
        {
            // Only show detected games or manually added ones
            if (detectedProfileNames.Contains(profile.Name) || _manuallyAddedProfiles.Contains(profile.Name))
            {
                Profiles.Add(profile);
            }
        }

        TotalProfileCount = _allProfiles.Count; // Show total available in driver
        FilteredProfileCount = Profiles.Count; // Show what we are displaying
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
    /// Gets or sets an error message specifically for the "Add Game" operation.
    /// </summary>
    [ObservableProperty]
    private string? _addGameErrorMessage;

    /// <summary>
    /// Creates a new game profile with the specified name and executable path.
    /// </summary>
    /// <returns>A task that represents the asynchronous creation operation.</returns>
    [RelayCommand]
    public async Task AddGameAsync()
    {
    AddGameErrorMessage = null;
    if (string.IsNullOrWhiteSpace(NewGameName) || string.IsNullOrWhiteSpace(NewGameExePath))
    {
        AddGameErrorMessage = "Please enter both a name and executable path.";
        return;
    }

    try
    {
        IsLoading = true;
        await _profileService.CreateProfileAsync(NewGameName, NewGameExePath);
        _manuallyAddedProfiles.Add(NewGameName);

        await LoadProfilesAsync();

        // Select the new profile
        var profile = Profiles.FirstOrDefault(p => p.Name.Equals(NewGameName, StringComparison.OrdinalIgnoreCase));
        if (profile != null)
        {
            SelectedProfile = profile;
        }

        // Reset fields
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

    // Fire and forget with cancellation support
    _ = LoadProfileDetailsAsync(value.Name, cancellationTokenSource.Token);
}

    /// <summary>
    /// Replaces an existing cancellation token source with a new one, cancelling the previous one.
    /// </summary>
    /// <param name="cancellationTokenSource">A reference to the cancellation token source to replace.</param>
    /// <returns>The newly created cancellation token source.</returns>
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

        // Only update if not cancelled (user may have selected another profile)
        if (!ct.IsCancellationRequested)
        {
            SelectedProfileDetails = details;

            Settings.Clear();
            PerformanceSettings.Clear();
            QualitySettings.Clear();
            DisplaySettings.Clear();
            DlssSettings.Clear();
            VrSettings.Clear();

            if (details != null)
            {
                foreach (var state in details.Settings.OrderBy(s => s.Definition.Category).ThenBy(s => s.Definition.Name))
                {
                    var vm = new SettingItemViewModel(state);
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

    // Debounce search for 150ms
    _ = PerformSearchAsync(value, cancellationTokenSource.Token);
}

/// <summary>
/// Performs the search with debounce delay.
/// </summary>
private async Task PerformSearchAsync(string searchText, CancellationToken ct)
{
    try
    {
        // Debounce delay
        await Task.Delay(150, ct);

        if (ct.IsCancellationRequested)
            return;

        // Update the profiles collection based on search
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

        // Notify that filtered collection has changed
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

/// <summary>
/// Disposes resources used by the ViewModel.
/// </summary>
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
