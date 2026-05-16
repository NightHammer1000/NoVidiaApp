using System;
using System.IO;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Win32.TaskScheduler;

namespace NoVidiaApp.Core.Services;

/// <summary>
/// Persists and applies application settings, including startup behavior and paths.
/// </summary>
/// <remarks>
/// This service handles the persistence of user preferences to a local JSON file 
/// and manages system-level integrations such as Windows Task Scheduler for auto-start.
/// It uses a <see cref="SemaphoreSlim"/> to ensure thread-safe write operations to the settings file.
/// </remarks>
public class AppSettingsService : IAppSettingsService
{
    /// <summary>
    /// The scheduled task name used for auto-start registration.
    /// </summary>
    private const string TaskName = "NoVidiaAppAutoStart";
    private readonly string _settingsPath;
    private readonly ILogger<AppSettingsService> _logger;
    private readonly SemaphoreSlim _saveLock = new(1, 1);

    private bool _startWithWindows;
    private bool _startMinimized;
    private bool _minimizeToTray;
    private bool _closeToTray;
    private string _driverDownloadPath = string.Empty;

    /// <summary>
    /// Gets or sets whether the app should auto-start at Windows logon.
    /// </summary>
    public bool StartWithWindows
    {
        get => _startWithWindows;
        set
        {
            if (_startWithWindows != value)
            {
                _startWithWindows = value;
                UpdateTaskScheduler(value);
                _ = SaveAsync();
            }
        }
    }

    /// <summary>
    /// Gets or sets whether the app should start minimized to the tray.
    /// </summary>
    public bool StartMinimized
    {
        get => _startMinimized;
        set
        {
            if (_startMinimized != value)
            {
                _startMinimized = value;
                // Update arguments in task scheduler if the task is active
                if (_startWithWindows)
                {
                    UpdateTaskScheduler(true);
                }
                _ = SaveAsync();
            }
        }
    }

    /// <summary>
    /// Gets or sets whether minimizing hides the window to the tray.
    /// </summary>
    public bool MinimizeToTray
    {
        get => _minimizeToTray;
        set
        {
            if (_minimizeToTray != value)
            {
                _minimizeToTray = value;
                _ = SaveAsync();
            }
        }
    }

    /// <summary>
    /// Gets or sets whether closing the window keeps the app in the tray.
    /// </summary>
    public bool CloseToTray
    {
        get => _closeToTray;
        set
        {
            if (_closeToTray != value)
            {
                _closeToTray = value;
                _ = SaveAsync();
            }
        }
    }

    /// <summary>
    /// Gets or sets the default download path for driver packages.
    /// </summary>
    public string DriverDownloadPath
    {
        get => _driverDownloadPath;
        set
        {
            if (_driverDownloadPath != value)
            {
                _driverDownloadPath = value;
                _ = SaveAsync();
            }
        }
    }

    /// <summary>
    /// Initializes the settings service and loads persisted values.
    /// </summary>
    /// <param name="logger">Logger for diagnostics and error reporting.</param>
    public AppSettingsService(ILogger<AppSettingsService> logger)
    {
        _logger = logger;
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var appFolder = Path.Combine(appData, "NoVidiaApp");
        if (!Directory.Exists(appFolder))
        {
            Directory.CreateDirectory(appFolder);
        }
        _settingsPath = Path.Combine(appFolder, "appsettings.json");

        // Default download path
        _driverDownloadPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "Downloads", "NVIDIA Drivers");

        Load();
    }

    /// <summary>
    /// Loads the persisted settings from disk into memory.
    /// </summary>
    private void Load()
    {
        if (File.Exists(_settingsPath))
        {
            try
            {
                var json = File.ReadAllText(_settingsPath);
                var settings = JsonSerializer.Deserialize<AppSettingsDto>(json);
                if (settings != null)
                {
                    // Set backing fields directly to avoid triggering side effects during load
                    _startWithWindows = settings.StartWithWindows;
                    _startMinimized = settings.StartMinimized;
                    _minimizeToTray = settings.MinimizeToTray;
                    _closeToTray = settings.CloseToTray;

                    if (!string.IsNullOrWhiteSpace(settings.DriverDownloadPath))
                    {
                        _driverDownloadPath = settings.DriverDownloadPath;
                    }

                    // Verify Task Scheduler state matches our settings?
                    // Optional: could re-register to ensure path is correct if moved.
                    // For now, let's assume if it says "StartWithWindows", we enforce it once.
                    // However, calling UpdateTaskScheduler here might slow down startup.
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to load settings from {Path}. Using defaults.", _settingsPath);
            }
        }
    }

    /// <summary>
    /// Persists the current settings to disk asynchronously.
    /// </summary>
    /// <returns>A task that completes when the settings file is written.</returns>
    private async System.Threading.Tasks.Task SaveAsync()
    {
        await _saveLock.WaitAsync();
        try
        {
            var settings = new AppSettingsDto
            {
                StartWithWindows = _startWithWindows,
                StartMinimized = _startMinimized,
                MinimizeToTray = _minimizeToTray,
                CloseToTray = _closeToTray,
                DriverDownloadPath = _driverDownloadPath
            };

            var json = JsonSerializer.Serialize(settings);
            await File.WriteAllTextAsync(_settingsPath, json);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save settings to {Path}", _settingsPath);
        }
        finally
        {
            _saveLock.Release();
        }
    }

    /// <summary>
    /// Creates or removes the scheduled task used for app auto-start.
    /// </summary>
    /// <param name="enable">Whether to register the task or remove it.</param>
    private void UpdateTaskScheduler(bool enable)
    {
        try
        {
            using var ts = TaskService.Instance;

            if (!enable)
            {
                var task = ts.FindTask(TaskName);
                if (task != null)
                {
                    ts.RootFolder.DeleteTask(TaskName);
                }
                return;
            }

            // Create Task
            var td = ts.NewTask();
            td.RegistrationInfo.Description = "Auto-start task for NoVidiaApp (Admin)";
            td.Principal.RunLevel = TaskRunLevel.Highest; // Run as Admin

            // Trigger on Logon
            td.Triggers.Add(new LogonTrigger { Enabled = true });

            // Action
            var executablePath = Environment.ProcessPath;
            if (string.IsNullOrEmpty(executablePath)) return;

            // Prepare arguments
            string args = "";
            if (_startMinimized) args = "--minimized";

            td.Actions.Add(new ExecAction(executablePath, args, Path.GetDirectoryName(executablePath)));

            // Settings for reliability
            td.Settings.DisallowStartIfOnBatteries = false;
            td.Settings.StopIfGoingOnBatteries = false;
            td.Settings.ExecutionTimeLimit = TimeSpan.Zero; // No timeout
            td.Settings.Priority = System.Diagnostics.ProcessPriorityClass.Normal;

            // Register
            ts.RootFolder.RegisterTaskDefinition(TaskName, td);
        }
        catch (Exception ex)
        {
            // If we aren't admin, this will fail. 
            // The app is supposedly running as admin, but safe catch is good.
            _logger.LogWarning(ex, "Failed to update task scheduler task '{TaskName}'", TaskName);
        }
    }

    /// <summary>
    /// DTO used for JSON persistence of app settings.
    /// </summary>
    private class AppSettingsDto
    {
        /// <summary>
        /// Gets or sets whether the app should auto-start at Windows logon.
        /// </summary>
        public bool StartWithWindows { get; set; }

        /// <summary>
        /// Gets or sets whether the app should start minimized to the tray.
        /// </summary>
        public bool StartMinimized { get; set; }

        /// <summary>
        /// Gets or sets whether minimizing hides the window to the tray.
        /// </summary>
        public bool MinimizeToTray { get; set; }

        /// <summary>
        /// Gets or sets whether closing the window keeps the app in the tray.
        /// </summary>
        public bool CloseToTray { get; set; }

        /// <summary>
        /// Gets or sets the download path for driver packages.
        /// </summary>
        public string? DriverDownloadPath { get; set; }
    }
}

