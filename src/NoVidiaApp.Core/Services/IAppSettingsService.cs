namespace NoVidiaApp.Core.Services;

/// <summary>
/// Provides access to persisted application settings and configuration.
/// </summary>
/// <remarks>
/// This service handles the storage and retrieval of user preferences. 
/// Settings are typically persisted to a local configuration file.
/// </remarks>
public interface IAppSettingsService
{
    /// <summary>
    /// Gets or sets a value indicating whether the application should automatically start when the user logs into Windows.
    /// </summary>
    /// <remarks>
    /// Implementation typically uses the Windows Task Scheduler to ensure the app launches with appropriate privileges.
    /// </remarks>
    bool StartWithWindows { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the application should start in a minimized state within the system tray.
    /// </summary>
    bool StartMinimized { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether minimizing the main window should hide it to the system tray instead of the taskbar.
    /// </summary>
    bool MinimizeToTray { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether closing the main window should keep the application running in the system tray.
    /// </summary>
    bool CloseToTray { get; set; }

    /// <summary>
    /// Gets or sets the absolute directory path where driver update packages will be downloaded.
    /// </summary>
    string DriverDownloadPath { get; set; }
}

