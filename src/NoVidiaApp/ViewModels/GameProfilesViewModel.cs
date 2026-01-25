using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using NoVidiaApp.Core.Models.Retro;
using NoVidiaApp.Core.Services;
using NoVidiaApp.Core.Models;
using System.IO;

namespace NoVidiaApp.ViewModels;

/// <summary>
/// ViewModel for the Game Profiles view.
/// Supports virtualization for displaying 5000+ profiles efficiently.
/// </summary>
/// <param name="profileService">The NVIDIA profile service for driver interaction.</param>
/// <param name="gameScanner">The service used to detect installed games.</param>
/// <param name="retroToolService">Service for managing retro tool versions.</param>
/// <param name="retroInjectionService">Service for injecting retro tools.</param>
/// <param name="filePickerService">Service for file/folder selection.</param>
/// <param name="logger">The logger instance for this ViewModel.</param>
public partial class GameProfilesViewModel(
    INvidiaProfileService profileService,
    GameScannerService gameScanner,
    IRetroToolService retroToolService,
    IRetroInjectionService retroInjectionService,
    IFilePickerService filePickerService,
    ILogger<GameProfilesViewModel> logger) : ViewModelBase, IDisposable
{
    private readonly INvidiaProfileService _profileService = profileService;
    private readonly GameScannerService _gameScanner = gameScanner;
    private readonly IRetroToolService _retroToolService = retroToolService;
    private readonly IRetroInjectionService _retroInjectionService = retroInjectionService;
    private readonly IFilePickerService _filePickerService = filePickerService;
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

    // Retro Compatibility Properties

    [ObservableProperty]
    private RetroTool? _selectedRetroTool;

    [ObservableProperty]
    private ObservableCollection<RetroToolVersion> _availableRetroVersions = [];

    [ObservableProperty]
    private RetroToolVersion? _selectedRetroVersion;

    [ObservableProperty]
    private object? _retroSettings;

    [ObservableProperty]
    private string? _detectedD3DInfo;

    [ObservableProperty]
    private string? _gameExePath;

    [ObservableProperty]
    private bool _showConflictPrompt;

    [ObservableProperty]
    private InjectionAnalysis? _pendingAnalysis;

    [ObservableProperty]
    private bool _showCleanupPrompt;

    [ObservableProperty]
    private bool _isRetroAnalysisPending;
    
    [ObservableProperty]
    private ObservableCollection<string> _availableGamePaths = [];

    [ObservableProperty]
    private bool _hasMultipleGamePaths;

    [ObservableProperty]
    private ObservableCollection<string> _manualD3DVersions = ["D3D9", "D3D10", "D3D11", "D3D12"];

    [ObservableProperty]
    private string? _selectedManualD3DVersion;

    [ObservableProperty]
    private bool _showManualD3DSelection;
    
    public IReadOnlyList<RetroTool?> AvailableRetroTools { get; } = [null, RetroTool.Dxvk, RetroTool.DgVoodoo];

    // Retro Compatibility Commands

    [RelayCommand]
    private async Task ApplyRetroToolAsync()
    {
        if (SelectedRetroTool == null || SelectedRetroVersion == null || RetroSettings == null || string.IsNullOrEmpty(GameExePath))
            return;

        try
        {
            IsRetroAnalysisPending = true;
            ErrorMessage = null;

            // First analyze for conflicts if we haven't already
            if (PendingAnalysis == null || PendingAnalysis.GamePath != GameExePath)
            {
                var analysis = await _retroInjectionService.AnalyzeGameAsync(GameExePath, SelectedRetroTool.Value);
                
                if (analysis.RequiresConflictResolution)
                {
                    PendingAnalysis = analysis;
                    ShowConflictPrompt = true;
                    IsRetroAnalysisPending = false;
                    return;
                }
                
                // Check if we need manual D3D selection
                if (!analysis.DetectedD3DVersions.Any() && string.IsNullOrEmpty(SelectedManualD3DVersion))
                {
                    PendingAnalysis = analysis;
                    ShowManualD3DSelection = true;
                    IsRetroAnalysisPending = false;
                    return;
                }
            }

            // Proceed with injection (default overwrite if no conflict prompt triggered)
            await DoInjectAsync(ConflictResolution.Overwrite);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to apply retro tool");
            ErrorMessage = $"Failed to apply retro tool: {ex.Message}";
        }
        finally
        {
            IsRetroAnalysisPending = false;
        }
    }

    [RelayCommand]
    private async Task RemoveRetroToolAsync()
    {
        ShowCleanupPrompt = true;
    }

    [RelayCommand]
    private void CancelCleanup()
    {
        ShowCleanupPrompt = false;
    }

    [RelayCommand]
    private async Task ConfirmCleanupAsync(CleanupScope scope)
    {
        if (string.IsNullOrEmpty(GameExePath)) return;

        try
        {
            ShowCleanupPrompt = false;
            IsRetroAnalysisPending = true;
            
            await _retroInjectionService.RemoveAsync(GameExePath, scope);
            
            // Reset state
            SelectedRetroTool = null;
            PendingAnalysis = null;
            DetectedD3DInfo = null;
            
            // Re-analyze to confirm clean state
            await AnalyzeGamePathAsync(GameExePath);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to remove retro tool");
            ErrorMessage = $"Failed to remove retro tool: {ex.Message}";
        }
        finally
        {
            IsRetroAnalysisPending = false;
        }
    }

    [RelayCommand]
    private async Task ResolveConflictAsync(ConflictResolution resolution)
    {
        ShowConflictPrompt = false;
        
        if (resolution == ConflictResolution.Abort)
        {
            PendingAnalysis = null;
            return;
        }

        await DoInjectAsync(resolution);
    }

    [RelayCommand]
    private async Task BrowseGameFolderAsync()
    {
        var folder = await _filePickerService.PickSingleFolderAsync("Select Game Folder");
        if (string.IsNullOrEmpty(folder) || SelectedProfileDetails == null) return;

        // Try to find matching exe from applications list
        var appNames = SelectedProfileDetails.Applications.ToHashSet(StringComparer.OrdinalIgnoreCase);
        
        var files = Directory.GetFiles(folder, "*.exe", SearchOption.TopDirectoryOnly);
        var matchingExe = files.FirstOrDefault(f => appNames.Contains(Path.GetFileName(f)));

        if (matchingExe != null)
        {
            GameExePath = matchingExe;
            await AnalyzeGamePathAsync(matchingExe);
        }
        else
        {
            ErrorMessage = $"No executable matching this profile found in {folder}";
        }
    }

    partial void OnSelectedRetroToolChanged(RetroTool? value)
    {
        if (value == null)
        {
            RetroSettings = null;
            return;
        }

        // Load versions
        _ = LoadRetroVersionsAsync(value.Value);

        // Initialize default settings
        RetroSettings = value.Value switch
        {
            RetroTool.Dxvk => new DxvkSettings 
            { 
                MaxFrameRate = 0, 
                EnableHDR = false, 
                SyncInterval = 0,
                SamplerAnisotropy = 16,
                MaxFeatureLevel = "11_0",
                ShaderModel = null,
                CustomDeviceId = null,
                LatencySleep = "0"
            },
            RetroTool.DgVoodoo => new DgVoodooSettings 
            { 
                OutputAPI = "Direct3D 11",
                VideoCard = "GeForce4 Ti 4800",
                Resolution = "Max",
                Filtering = "App driven",
                Antialiasing = "App driven",
                ScalingMode = "Stretched, keep Aspect Ratio",
                Brightness = 0,
                FpsLimit = 0
            },
            _ => null
        };
    }
    
    partial void OnGameExePathChanged(string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            _ = AnalyzeGamePathAsync(value);
        }
    }

    private async Task LoadRetroVersionsAsync(RetroTool tool)
    {
        try
        {
            var versions = await _retroToolService.GetDownloadedVersionsAsync(tool);
            AvailableRetroVersions = new ObservableCollection<RetroToolVersion>(versions.OrderByDescending(v => v.Version));
            SelectedRetroVersion = AvailableRetroVersions.FirstOrDefault();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load retro tool versions");
        }
    }

    private async Task AnalyzeGamePathAsync(string path)
    {
        if (string.IsNullOrEmpty(path)) return;

        try
        {
            IsRetroAnalysisPending = true;
            
            // Check current status first
            var status = await _retroInjectionService.GetStatusAsync(path);
            if (status != null)
            {
                SelectedRetroTool = status.Tool;
                // We might need to load versions to select the correct one
                await LoadRetroVersionsAsync(status.Tool);
                SelectedRetroVersion = AvailableRetroVersions.FirstOrDefault(v => v.Version == status.Version);
                
                // TODO: Load settings from status.ConfigPath if we implemented config parsing
                // For now, we use defaults as config parsing wasn't in the immediate plan
            }

            // If we have a tool selected, analyze it
            if (SelectedRetroTool.HasValue)
            {
                var analysis = await _retroInjectionService.AnalyzeGameAsync(path, SelectedRetroTool.Value);
                DetectedD3DInfo = $"D3D: {string.Join(", ", analysis.DetectedD3DVersions)} ({analysis.Bitness})";
                
                if (!analysis.DetectedD3DVersions.Any())
                {
                    DetectedD3DInfo = $"Unknown D3D ({analysis.Bitness}) - Manual Selection Required";
                }
            }
            else
            {
                // Default to DXVK analysis to show info
                var analysis = await _retroInjectionService.AnalyzeGameAsync(path, RetroTool.Dxvk);
                DetectedD3DInfo = $"D3D: {string.Join(", ", analysis.DetectedD3DVersions)} ({analysis.Bitness})";
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to analyze game path");
            DetectedD3DInfo = "Analysis Failed";
        }
        finally
        {
            IsRetroAnalysisPending = false;
        }
    }

    private async Task DoInjectAsync(ConflictResolution resolution)
    {
        if (string.IsNullOrEmpty(GameExePath) || !SelectedRetroTool.HasValue || SelectedRetroVersion == null || RetroSettings == null)
            return;

        try
        {
            IsRetroAnalysisPending = true;
            await _retroInjectionService.InjectAsync(
                GameExePath, 
                SelectedRetroTool.Value, 
                SelectedRetroVersion.Version, 
                RetroSettings, 
                resolution,
                SelectedManualD3DVersion);

            await AnalyzeGamePathAsync(GameExePath);
            PendingAnalysis = null;
            ShowManualD3DSelection = false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to inject retro tool");
            ErrorMessage = $"Injection failed: {ex.Message}";
        }
        finally
        {
            IsRetroAnalysisPending = false;
        }
    }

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
                // Reset Retro state
                SelectedRetroTool = null;
                GameExePath = null;
                DetectedD3DInfo = null;
                AvailableGamePaths.Clear();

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

                // Attempt to auto-discover game path
                if (details.Applications.Count > 0)
                {
                    var paths = new List<string>();
                    foreach (var app in details.Applications)
                    {
                        var knownPaths = _retroInjectionService.FindKnownPathsForExe(app);
                        paths.AddRange(knownPaths);
                    }
                    
                    AvailableGamePaths = new ObservableCollection<string>(paths.Distinct());
                    HasMultipleGamePaths = AvailableGamePaths.Count > 1;
                    
                    if (AvailableGamePaths.Count == 1)
                    {
                        GameExePath = AvailableGamePaths[0];
                    }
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
