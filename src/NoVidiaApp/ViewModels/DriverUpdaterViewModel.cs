using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NoVidiaApp.Core.Models;
using NoVidiaApp.Core.Services;

namespace NoVidiaApp.ViewModels;

/// <summary>
/// ViewModel for the Driver Updater view.
/// Handles checking for updates, downloading, and installing NVIDIA drivers.
/// </summary>
public partial class DriverUpdaterViewModel : ViewModelBase, IDisposable
{
    /// <summary>
    /// Service for identifying installed GPU and OS details.
    /// </summary>
    private readonly IGpuIdentifierService _gpuService;

    /// <summary>
    /// Service for checking for driver updates and managing downloads.
    /// </summary>
    private readonly IDriverUpdateService _updateService;

    /// <summary>
    /// Service for accessing application settings.
    /// </summary>
    private readonly IAppSettingsService _appSettings;

    /// <summary>
    /// Token source for cancelling ongoing driver downloads.
    /// </summary>
    private CancellationTokenSource? _downloadCts;

    /// <summary>
    /// Tracks whether the object has been disposed.
    /// </summary>
    private bool _disposed;

    /// <summary>
    /// Gets or sets a value indicating whether an operation is currently loading.
    /// </summary>
    [ObservableProperty]
    private bool _isLoading;

    /// <summary>
    /// Gets or sets a value indicating whether a driver download is in progress.
    /// </summary>
    [ObservableProperty]
    private bool _isDownloading;

    /// <summary>
    /// Gets or sets a value indicating whether a driver installation is in progress.
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(InstallDriverCommand))]
    [NotifyCanExecuteChangedFor(nameof(InstallDriverSilentCommand))]
    [NotifyCanExecuteChangedFor(nameof(CheckForUpdateCommand))]
    [NotifyCanExecuteChangedFor(nameof(DownloadDriverCommand))]
    private bool _isInstalling;

    /// <summary>
    /// Gets or sets the current error message, if any.
    /// </summary>
    [ObservableProperty]
    private string? _errorMessage;

    /// <summary>
    /// Gets or sets the status message displayed in the UI.
    /// </summary>
    [ObservableProperty]
    private string _statusMessage = "Ready";

    /// <summary>
    /// Gets or sets the detected NVIDIA GPU information.
    /// </summary>
    [ObservableProperty]
    private GpuInfo? _detectedGpu;

    /// <summary>
    /// Gets or sets the detected Operating System information.
    /// </summary>
    [ObservableProperty]
    private OsInfo? _detectedOs;

    /// <summary>
    /// Gets or sets the currently installed driver version.
    /// </summary>
    [ObservableProperty]
    private string _installedVersion = "Unknown";

    /// <summary>
    /// Gets or sets the display name of the detected GPU.
    /// </summary>
    [ObservableProperty]
    private string _gpuName = "Detecting...";

    /// <summary>
    /// Gets or sets information about the available driver update, if any.
    /// </summary>
    [ObservableProperty]
    private DriverUpdateInfo? _availableUpdate;

    /// <summary>
    /// Gets or sets a value indicating whether a newer driver version is available.
    /// </summary>
    [ObservableProperty]
    private bool _isUpdateAvailable;

    /// <summary>
    /// Gets or sets a value indicating whether Studio drivers are preferred over Game Ready drivers.
    /// </summary>
    [ObservableProperty]
    private bool _preferStudioDriver;

    /// <summary>
    /// Gets or sets the latest driver version available from NVIDIA.
    /// </summary>
    [ObservableProperty]
    private string _latestVersion = "Unknown";

    /// <summary>
    /// Gets or sets the type of driver currently being checked or downloaded.
    /// </summary>
    [ObservableProperty]
    private string _driverType = "Game Ready Driver";

    /// <summary>
    /// Gets or sets the current download progress as a percentage.
    /// </summary>
    [ObservableProperty]
    private double _downloadPercent;

    /// <summary>
    /// Gets or sets the formatted size of data downloaded so far.
    /// </summary>
    [ObservableProperty]
    private string _downloadedSize = "";

    /// <summary>
    /// Gets or sets the formatted total size of the driver package.
    /// </summary>
    [ObservableProperty]
    private string _totalSize = "";

    /// <summary>
    /// Gets or sets the local file path where the driver was downloaded.
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(InstallDriverCommand))]
    [NotifyCanExecuteChangedFor(nameof(InstallDriverSilentCommand))]
    private string? _downloadedFilePath;

    /// <summary>
    /// Gets or sets a value indicating whether the downloaded driver is ready for installation.
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(InstallDriverCommand))]
    [NotifyCanExecuteChangedFor(nameof(InstallDriverSilentCommand))]
    private bool _canInstall;

    /// <summary>
    /// Gets or sets the current download speed as a formatted string.
    /// </summary>
    [ObservableProperty]
    private string _downloadSpeed = "";

    /// <summary>
    /// Gets a value indicating whether a driver is available to download.
    /// </summary>
    public bool HasDriverAvailable => AvailableUpdate != null;

    /// <summary>
    /// Gets a value indicating whether release notes are available.
    /// </summary>
    public bool HasReleaseNotes => !string.IsNullOrEmpty(AvailableUpdate?.ReleaseNotes);

    /// <summary>
    /// Initializes a new instance of the <see cref="DriverUpdaterViewModel"/> class.
    /// </summary>
    /// <param name="gpuService">The GPU identification service.</param>
    /// <param name="updateService">The driver update service.</param>
    /// <param name="appSettings">The application settings service.</param>
    public DriverUpdaterViewModel(
        IGpuIdentifierService gpuService,
        IDriverUpdateService updateService,
        IAppSettingsService appSettings)
    {
        _gpuService = gpuService;
        _updateService = updateService;
        _appSettings = appSettings;
    }

    /// <summary>
    /// Handles changes to the <see cref="PreferStudioDriver"/> property to refresh the update check.
    /// </summary>
    /// <param name="value">The new preference for Studio drivers.</param>
    partial void OnPreferStudioDriverChanged(bool value)
    {
        DriverType = value ? "Studio Driver" : "Game Ready Driver";

        // Re-check when driver type preference changes
        if (DetectedGpu != null)
        {
            _ = CheckForUpdateAsync();
        }
    }

    /// <summary>
    /// Notifies dependent properties and commands when the available update changes.
    /// </summary>
    /// <param name="value">The new available update information.</param>
    partial void OnAvailableUpdateChanged(DriverUpdateInfo? value)
    {
        OnPropertyChanged(nameof(HasDriverAvailable));
        OnPropertyChanged(nameof(HasReleaseNotes));
        DownloadDriverCommand.NotifyCanExecuteChanged();
    }

    /// <summary>
    /// Notifies commands that their execution state may have changed during loading.
    /// </summary>
    /// <param name="value">The current loading state.</param>
    partial void OnIsLoadingChanged(bool value)
    {
        DownloadDriverCommand.NotifyCanExecuteChanged();
    }

    /// <summary>
    /// Notifies commands that their execution state may have changed during downloading.
    /// </summary>
    /// <param name="value">The current downloading state.</param>
    partial void OnIsDownloadingChanged(bool value)
    {
        DownloadDriverCommand.NotifyCanExecuteChanged();
    }

    /// <summary>
    /// Initializes the view model by detecting the GPU and checking for updates.
    /// </summary>
    public async Task InitializeAsync()
    {
        if (IsLoading) return;

        try
        {
            IsLoading = true;
            ErrorMessage = null;
            StatusMessage = "Detecting GPU...";

            var gpus = await _gpuService.DetectGpusAsync();

            if (gpus.Count == 0)
            {
                ErrorMessage = "No NVIDIA GPU detected";
                StatusMessage = "No GPU found";
                return;
            }

            // Use first valid GPU (one with a product family ID)
            DetectedGpu = gpus.FirstOrDefault(g => g.ProductFamilyId.HasValue) ?? gpus[0];
            DetectedOs = _gpuService.GetOsInfo();

            GpuName = DetectedGpu.Name;
            InstalledVersion = DetectedGpu.InstalledDriverVersion;

            if (DetectedGpu.ProductFamilyId is null)
            {
                ErrorMessage = $"GPU '{DetectedGpu.Name}' not found in database. Updates may not work.";
                StatusMessage = "GPU not in database";
                return;
            }

            StatusMessage = $"Found {DetectedGpu.Name}";

            await CheckForUpdateAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Failed to detect GPU: {ex.Message}";
            StatusMessage = "Detection failed";
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>
    /// Checks for available driver updates from NVIDIA.
    /// </summary>
    [RelayCommand]
    private async Task CheckForUpdateAsync()
    {
        if (DetectedGpu is null || DetectedOs is null) return;

        try
        {
            IsLoading = true;
            ErrorMessage = null;
            StatusMessage = "Checking for updates...";

            AvailableUpdate = await _updateService.CheckForUpdateAsync(
                DetectedGpu, DetectedOs, PreferStudioDriver);

            if (AvailableUpdate != null)
            {
                LatestVersion = AvailableUpdate.Version;
                IsUpdateAvailable = AvailableUpdate.IsUpdateAvailable;
                TotalSize = AvailableUpdate.FileSizeFormatted;

                if (IsUpdateAvailable)
                {
                    StatusMessage = $"Update available: v{AvailableUpdate.Version} ({AvailableUpdate.FileSizeFormatted})";
                }
                else
                {
                    StatusMessage = $"You're up to date (v{AvailableUpdate.Version})";
                }
            }
            else
            {
                LatestVersion = "Unknown";
                IsUpdateAvailable = false;
                StatusMessage = "Could not check for updates. Check your connection.";
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Update check failed: {ex.Message}";
            StatusMessage = "Check failed";
        }
        finally
        {
            IsLoading = false;
        }
    }

    /// <summary>
    /// Downloads the driver package.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanDownload))]
    private async Task DownloadDriverAsync()
    {
        if (AvailableUpdate is null) return;

        _downloadCts = new CancellationTokenSource();

        try
        {
            IsDownloading = true;
            DownloadPercent = 0;
            ErrorMessage = null;
            CanInstall = false;

            var downloadPath = _appSettings.DriverDownloadPath;
            if (string.IsNullOrWhiteSpace(downloadPath))
            {
                downloadPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "NVIDIA Drivers");
            }

            var progress = new Progress<DownloadProgress>(p =>
            {
                DownloadPercent = p.PercentComplete;
                DownloadedSize = p.BytesDownloadedFormatted;
                TotalSize = p.TotalBytesFormatted;
                StatusMessage = $"Downloading... {p.PercentComplete:F1}% ({p.BytesDownloadedFormatted} / {p.TotalBytesFormatted})";
            });

            DownloadedFilePath = await _updateService.DownloadDriverAsync(
                AvailableUpdate, downloadPath, progress, _downloadCts.Token);

            StatusMessage = "Download complete!";
            CanInstall = true;
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Download cancelled";
            DownloadedFilePath = null;
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Download failed: {ex.Message}";
            StatusMessage = "Download failed";
            DownloadedFilePath = null;
        }
        finally
        {
            IsDownloading = false;
            _downloadCts?.Dispose();
            _downloadCts = null;
        }
    }

    /// <summary>
    /// Determines whether the driver download command can be executed.
    /// </summary>
    /// <returns><c>true</c> if a download can be started; otherwise, <c>false</c>.</returns>
    private bool CanDownload() => AvailableUpdate != null && !IsDownloading && !IsLoading;

    /// <summary>
    /// Determines whether the driver installation command can be executed.
    /// </summary>
    /// <returns><c>true</c> if an installation can be started; otherwise, <c>false</c>.</returns>
    private bool CanRunInstall() => CanInstall && !IsInstalling && !string.IsNullOrEmpty(DownloadedFilePath) &&
                                     File.Exists(DownloadedFilePath);


    /// <summary>
    /// Opens the download folder in Explorer.
    /// </summary>
    [RelayCommand]
    private void OpenDownloadFolder()
    {
        if (string.IsNullOrEmpty(DownloadedFilePath)) return;

        var folder = Path.GetDirectoryName(DownloadedFilePath);
        if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
        {
            System.Diagnostics.Process.Start("explorer.exe", folder);
        }
    }

    /// <summary>
    /// Cancels the current download operation.
    /// </summary>
    [RelayCommand]
    private void CancelDownload()
    {
        _downloadCts?.Cancel();
    }

    /// <summary>
    /// Launches the NVIDIA installer with full UI.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanRunInstall))]
    private async Task InstallDriverAsync()
    {
        if (string.IsNullOrEmpty(DownloadedFilePath) || !File.Exists(DownloadedFilePath)) return;

        try
        {
            IsInstalling = true;
            // Prevent other actions
            _downloadCts?.Cancel(); // Ensure no download conflicts, though UI should prevent this

            var oldStatus = StatusMessage;
            StatusMessage = "Installing driver...";

            await _updateService.InstallDriverAsync(DownloadedFilePath, silent: false);

            StatusMessage = "Installation complete. Refreshing...";

            // Re-detect GPU and check for updates to verify new version
            await InitializeAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Installation failed: {ex.Message}";
            StatusMessage = "Installation failed";
        }
        finally
        {
            IsInstalling = false;
        }
    }

    /// <summary>
    /// Launches the NVIDIA installer in silent/express mode.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanRunInstall))]
    private async Task InstallDriverSilentAsync()
    {
        if (string.IsNullOrEmpty(DownloadedFilePath) || !File.Exists(DownloadedFilePath)) return;

        try
        {
            IsInstalling = true;
            StatusMessage = "Installing driver (Silent)...";

            await _updateService.InstallDriverAsync(DownloadedFilePath, silent: true);

            StatusMessage = "Installation complete. Refreshing...";
            await InitializeAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Installation failed: {ex.Message}";
            StatusMessage = "Installation failed";
        }
        finally
        {
            IsInstalling = false;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _downloadCts?.Cancel();
        _downloadCts?.Dispose();

        GC.SuppressFinalize(this);
    }
}
