using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NoVidiaApp.Core.Services;

namespace NoVidiaApp.ViewModels;

/// <summary>
/// Exposes application settings for binding and persistence.
/// </summary>
/// <remarks>
/// Provides a thin UI-facing wrapper over <see cref="IAppSettingsService"/> while
/// enabling user interactions such as folder selection.
/// </remarks>
public partial class SettingsViewModel : ViewModelBase
{
    /// <summary>
    /// Stores application settings data.
    /// </summary>
    private readonly IAppSettingsService _appSettings;

    /// <summary>
    /// Provides file system selection dialogs.
    /// </summary>
    private readonly IFilePickerService _filePicker;

    /// <summary>
    /// Initializes a new instance of the <see cref="SettingsViewModel"/> class.
    /// </summary>
    /// <param name="appSettings">The settings service used to store preferences.</param>
    /// <param name="filePicker">The service used to pick folders for downloads.</param>
    public SettingsViewModel(IAppSettingsService appSettings, IFilePickerService filePicker)
    {
        _appSettings = appSettings;
        _filePicker = filePicker;
    }

    /// <summary>
    /// Opens a folder picker to update the driver download path.
    /// </summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <remarks>
    /// Updates <see cref="DriverDownloadPath"/> only when a valid selection is returned.
    /// </remarks>
    [RelayCommand]
    private async Task BrowseDownloadPathAsync()
    {
        var result = await _filePicker.PickSingleFolderAsync("Select Download Folder", DriverDownloadPath);
        if (!string.IsNullOrEmpty(result))
        {
            DriverDownloadPath = result;
        }
    }

    /// <summary>
    /// Gets or sets the folder used to store downloaded driver packages.
    /// </summary>
    public string DriverDownloadPath
    {
        get => _appSettings.DriverDownloadPath;
        set
        {
            if (_appSettings.DriverDownloadPath != value)
            {
                OnPropertyChanging();
                _appSettings.DriverDownloadPath = value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether the app starts with Windows.
    /// </summary>
    /// <remarks>
    /// Updates <see cref="StartMinimized"/> visibility to reflect start-at-login behavior.
    /// </remarks>
    public bool StartWithWindows
    {
        get => _appSettings.StartWithWindows;
        set
        {
            if (_appSettings.StartWithWindows != value)
            {
                OnPropertyChanging();
                _appSettings.StartWithWindows = value;
                OnPropertyChanged();
                // If we disable start with windows, start minimized implies nothing until re-enabled
                OnPropertyChanged(nameof(StartMinimized));
            }
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether the app starts minimized.
    /// </summary>
    public bool StartMinimized
    {
        get => _appSettings.StartMinimized;
        set
        {
            if (_appSettings.StartMinimized != value)
            {
                OnPropertyChanging();
                _appSettings.StartMinimized = value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether the app minimizes to the system tray.
    /// </summary>
    public bool MinimizeToTray
    {
        get => _appSettings.MinimizeToTray;
        set
        {
            if (_appSettings.MinimizeToTray != value)
            {
                OnPropertyChanging();
                _appSettings.MinimizeToTray = value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether closing the window sends the app to the tray.
    /// </summary>
    public bool CloseToTray
    {
        get => _appSettings.CloseToTray;
        set
        {
            if (_appSettings.CloseToTray != value)
            {
                OnPropertyChanging();
                _appSettings.CloseToTray = value;
                OnPropertyChanged();
            }
        }
    }
}

