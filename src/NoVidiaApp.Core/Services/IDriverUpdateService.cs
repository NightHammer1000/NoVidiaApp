using NoVidiaApp.Core.Models;

namespace NoVidiaApp.Core.Services;

/// <summary>
/// Service for checking, downloading, and installing NVIDIA driver updates.
/// </summary>
/// <remarks>
/// This service interacts with NVIDIA's update APIs and download servers to provide
/// a streamlined driver management experience without the overhead of GeForce Experience.
/// </remarks>
public interface IDriverUpdateService
{
    /// <summary>
    /// Checks for available driver updates from NVIDIA's servers.
    /// </summary>
    /// <param name="gpu">The GPU hardware information used to identify compatible drivers.</param>
    /// <param name="os">The operating system information used to identify compatible drivers.</param>
    /// <param name="preferStudioDriver">If <see langword="true"/>, searches for NVIDIA Studio Drivers; otherwise, searches for Game Ready Drivers.</param>
    /// <param name="ct">A token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the <see cref="DriverUpdateInfo"/> if an update is found; otherwise, <see langword="null"/>.</returns>
    Task<DriverUpdateInfo?> CheckForUpdateAsync(
        GpuInfo gpu,
        OsInfo os,
        bool preferStudioDriver = false,
        CancellationToken ct = default);

    /// <summary>
    /// Downloads a driver package to a specified destination directory.
    /// </summary>
    /// <param name="updateInfo">The driver update information obtained from <see cref="CheckForUpdateAsync"/>.</param>
    /// <param name="destinationFolder">The directory where the installer file will be saved.</param>
    /// <param name="progress">An optional progress reporter for monitoring download completion.</param>
    /// <param name="ct">A token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the full path to the downloaded installer file.</returns>
    Task<string> DownloadDriverAsync(
        DriverUpdateInfo updateInfo,
        string destinationFolder,
        IProgress<DownloadProgress>? progress = null,
        CancellationToken ct = default);

    /// <summary>
    /// Launches the driver installer process.
    /// </summary>
    /// <param name="installerPath">The full path to the driver installer executable.</param>
    /// <param name="silent">If <see langword="true"/>, the installer is launched in silent mode (/s /noreboot).</param>
    /// <returns>A task that represents the asynchronous operation. The task completes when the installer process has been successfully started.</returns>
    /// <remarks>This method does not wait for the installation to complete, as the installer may require a reboot or close the calling application.</remarks>
    Task LaunchInstallerAsync(string installerPath, bool silent = false);
}
