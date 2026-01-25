using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NoVidiaApp.Core.Services;
using System;
using System.ComponentModel;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;

namespace NoVidiaApp.ViewModels;

/// <summary>
/// Orchestrates top-level navigation, status, and lifecycle behaviors for the main window.
/// </summary>
/// <remarks>
/// Coordinates child view models and bridges UI commands to the underlying services.
/// </remarks>
public partial class MainWindowViewModel : ViewModelBase, IDisposable
{
    /// <summary>
    /// Provides driver profile access and availability details.
    /// </summary>
    private readonly INvidiaProfileService _profileService;

    /// <summary>
    /// Tracks whether the view model has been disposed.
    /// </summary>
    private bool _disposed;

    /// <summary>
    /// Gets or sets the index of the currently selected navigation tab.
    /// </summary>
    [ObservableProperty]
    private int _selectedNavIndex;

    /// <summary>
    /// Gets or sets the displayed NVIDIA driver version string.
    /// </summary>
    [ObservableProperty]
    private string _driverVersion = "Unknown";

    /// <summary>
    /// Gets or sets a value indicating whether an NVIDIA GPU and driver are available on the system.
    /// </summary>
    [ObservableProperty]
    private bool _isNvidiaAvailable;

    /// <summary>
    /// Gets or sets the status message displayed in the application's bottom status bar.
    /// </summary>
    [ObservableProperty]
    private string _statusMessage = "Ready";

    /// <summary>
    /// Gets the Global Profile view model for the main content area.
    /// </summary>
    public GlobalProfileViewModel GlobalProfile { get; }

    /// <summary>
    /// Gets the Game Profiles view model for the main content area.
    /// </summary>
    public GameProfilesViewModel GameProfiles { get; }

    /// <summary>
    /// Gets the driver updater view model for update workflows.
    /// </summary>
    public DriverUpdaterViewModel DriverUpdater { get; }

    /// <summary>
    /// Gets the settings view model for application preferences.
    /// </summary>
    public SettingsViewModel Settings { get; }

    /// <summary>
    /// Gets the about view model for product information.
    /// </summary>
    public AboutViewModel About { get; }

    /// <summary>
    /// Gets the retro view model for managing DXVK and dgVoodoo versions.
    /// </summary>
    public RetroViewModel Retro { get; }

    /// <summary>
    /// Gets a value indicating whether the application is exiting explicitly.
    /// </summary>
    public bool IsExiting { get; private set; }

    /// <summary>
    /// Gets a value indicating whether there are unsaved changes in the global profile.
    /// </summary>
    public bool HasUnsavedChanges => GlobalProfile.HasUnsavedChanges;

    /// <summary>
    /// Initializes a new instance of the <see cref="MainWindowViewModel"/> class.
    /// </summary>
    /// <param name="profileService">The profile service used to query NVIDIA driver information.</param>
    /// <param name="globalProfileViewModel">The global profile view model.</param>
    /// <param name="gameProfilesViewModel">The game profiles view model.</param>
    /// <param name="driverUpdaterViewModel">The driver updater view model.</param>
    /// <param name="settingsViewModel">The settings view model.</param>
    /// <param name="aboutViewModel">The about view model.</param>
    /// <param name="retroViewModel">The retro view model.</param>
    public MainWindowViewModel(
        INvidiaProfileService profileService,
        GlobalProfileViewModel globalProfileViewModel,
        GameProfilesViewModel gameProfilesViewModel,
        DriverUpdaterViewModel driverUpdaterViewModel,
        SettingsViewModel settingsViewModel,
        AboutViewModel aboutViewModel,
        RetroViewModel retroViewModel)
    {
        _profileService = profileService;
        GlobalProfile = globalProfileViewModel;
        GameProfiles = gameProfilesViewModel;
        DriverUpdater = driverUpdaterViewModel;
        Settings = settingsViewModel;
        About = aboutViewModel;
        Retro = retroViewModel;

        // Subscribe to changes from GlobalProfile (using named handler for proper cleanup)
        GlobalProfile.PropertyChanged += OnGlobalProfilePropertyChanged;

        // Initialize driver info
        InitializeDriverInfo();

        // Load global profile asynchronously (fire-and-forget with error handling in LoadProfileAsync)
        SelectedNavIndex = 0;
        _ = GlobalProfile.LoadProfileAsync();
    }

    /// <summary>
    /// Initializes the driver availability state and UI status message.
    /// </summary>
    /// <remarks>
    /// Reads availability and version information from <see cref="INvidiaProfileService"/>.
    /// </remarks>
    private void InitializeDriverInfo()
    {
        IsNvidiaAvailable = _profileService.IsAvailable;
        DriverVersion = _profileService.DriverVersion ?? "Not detected";

        if (IsNvidiaAvailable)
        {
            StatusMessage = "Ready";
        }
        else
        {
            StatusMessage = "NVIDIA driver not detected";
        }
    }

    /// <summary>
    /// Responds to navigation index updates to load deferred content.
    /// </summary>
    /// <param name="value">The newly selected navigation index.</param>
    /// <remarks>
    /// Lazily initializes the game profiles list and the driver updater when their
    /// respective navigation tabs are first selected.
    /// </remarks>
    partial void OnSelectedNavIndexChanged(int value)
    {
        // Load game profiles on first navigation to that tab
        if (value == 1 && GameProfiles.Profiles.Count == 0 && !GameProfiles.IsLoading)
        {
            _ = GameProfiles.LoadProfilesAsync();
        }

        // Initialize driver updater on first navigation to that tab
        if (value == 2 && DriverUpdater.DetectedGpu is null && !DriverUpdater.IsLoading)
        {
            _ = DriverUpdater.InitializeAsync();
        }

        // Initialize retro tools on first navigation to that tab
        if (value == 5 && Retro.AvailableVersions.Count == 0 && !Retro.IsLoading)
        {
            _ = Retro.InitializeAsync();
        }
    }

    /// <summary>
    /// Navigates to the global profile tab.
    /// </summary>
    [RelayCommand]
    private void NavigateToGlobal()
    {
        SelectedNavIndex = 0;
    }

    /// <summary>
    /// Navigates to the game profiles tab.
    /// </summary>
    [RelayCommand]
    private void NavigateToGameProfiles()
    {
        SelectedNavIndex = 1;
    }

    /// <summary>
    /// Navigates to the driver updater tab.
    /// </summary>
    [RelayCommand]
    private void NavigateToDriverUpdater()
    {
        SelectedNavIndex = 2;
    }

    /// <summary>
    /// Navigates to the settings tab.
    /// </summary>
    [RelayCommand]
    private void NavigateToSettings()
    {
        SelectedNavIndex = 3;
    }

    /// <summary>
    /// Navigates to the about tab.
    /// </summary>
    [RelayCommand]
    private void NavigateToAbout()
    {
        SelectedNavIndex = 4;
    }

    /// <summary>
    /// Navigates to the retro tab.
    /// </summary>
    [RelayCommand]
    private void NavigateToRetro()
    {
        SelectedNavIndex = 5;
    }

    /// <summary>
    /// Applies pending global profile changes.
    /// </summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <remarks>
    /// Updates the status message to reflect progress and any resulting errors.
    /// </remarks>
    [RelayCommand]
    private async Task ApplyChanges()
    {
        StatusMessage = "Applying changes...";
        await GlobalProfile.ApplyChangesAsync();
        StatusMessage = GlobalProfile.ErrorMessage ?? "Changes applied successfully";
    }

    /// <summary>
    /// Discards pending changes without saving.
    /// </summary>
    [RelayCommand]
    private void DiscardChanges()
    {
        GlobalProfile.RevertChanges();
        StatusMessage = "Changes discarded";
    }

    /// <summary>
    /// Resets all NVIDIA driver settings to factory defaults.
    /// </summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <remarks>
    /// Updates the status message to reflect progress and any resulting errors.
    /// </remarks>
    [RelayCommand]
    private async Task ResetToDefaultsAsync()
    {
        StatusMessage = "Resetting to factory defaults...";
        await GlobalProfile.RestoreFactoryDefaultsAsync();
        StatusMessage = GlobalProfile.ErrorMessage ?? "All settings reset to factory defaults";
    }

    /// <summary>
    /// Refreshes global profile data and driver availability.
    /// </summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <remarks>
    /// Invokes the global profile refresh and re-queries driver information.
    /// </remarks>
    [RelayCommand]
    private async Task RefreshProfiles()
    {
        StatusMessage = "Refreshing...";
        await GlobalProfile.RefreshAsync();
        InitializeDriverInfo();
        StatusMessage = "Profiles refreshed";
    }

    /// <summary>
    /// Restores the main window when the application is minimized.
    /// </summary>
    [RelayCommand]
    private void ShowApp()
    {
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow?.Show();
            desktop.MainWindow?.Activate();
            if (desktop.MainWindow != null)
                desktop.MainWindow.WindowState = WindowState.Normal;
        }
    }

    /// <summary>
    /// Exits the application through the desktop lifetime.
    /// </summary>
    /// <remarks>
    /// Sets <see cref="IsExiting"/> so the host can distinguish explicit exits from tray close behavior.
    /// </remarks>
    [RelayCommand]
    private void ExitApp()
    {
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            IsExiting = true;
            desktop.Shutdown();
        }
    }

    /// <summary>
    /// Handles the global profile property change event to update dependent UI state.
    /// </summary>
    /// <param name="sender">The event sender.</param>
    /// <param name="e">The property change event arguments.</param>
    /// <remarks>
    /// Raises <see cref="HasUnsavedChanges"/> notifications when the global profile changes.
    /// </remarks>
    private void OnGlobalProfilePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(GlobalProfileViewModel.HasUnsavedChanges))
        {
            OnPropertyChanged(nameof(HasUnsavedChanges));
        }
    }

    /// <summary>
    /// Disposes managed resources and unsubscribes from event handlers.
    /// </summary>
    /// <remarks>
    /// Releases subscriptions to avoid memory leaks when the main window is closed.
    /// </remarks>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        GlobalProfile.PropertyChanged -= OnGlobalProfilePropertyChanged;
        GameProfiles.Dispose();
        DriverUpdater.Dispose();
        // Settings typically doesn't need disposal unless it subscribes to events, but for now it's fine.

        GC.SuppressFinalize(this);
    }
}
