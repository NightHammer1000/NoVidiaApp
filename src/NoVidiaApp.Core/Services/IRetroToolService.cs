#nullable enable

using NoVidiaApp.Core.Models;
using NoVidiaApp.Core.Models.Retro;

namespace NoVidiaApp.Core.Services;

/// <summary>
/// Service for managing retro tool versions (DXVK, dgVoodoo).
/// Handles downloading, caching, and version management.
/// </summary>
public interface IRetroToolService
{
    /// <summary>
    /// Retrieves all available versions of a retro tool from the remote repository.
    /// </summary>
    /// <param name="tool">The retro tool to query.</param>
    /// <param name="ct">A token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains a read-only list of available versions.</returns>
    Task<IReadOnlyList<RetroToolVersion>> GetAvailableVersionsAsync(RetroTool tool, CancellationToken ct = default);

    /// <summary>
    /// Downloads a specific version of a retro tool to the local cache.
    /// </summary>
    /// <param name="version">The version to download.</param>
    /// <param name="progress">Optional progress reporter for download status.</param>
    /// <param name="ct">A token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    Task DownloadVersionAsync(RetroToolVersion version, IProgress<DownloadProgress>? progress = null, CancellationToken ct = default);

    /// <summary>
    /// Retrieves all versions of a retro tool that have been downloaded and cached locally.
    /// </summary>
    /// <param name="tool">The retro tool to query.</param>
    /// <param name="ct">A token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains a read-only list of downloaded versions.</returns>
    Task<IReadOnlyList<RetroToolVersion>> GetDownloadedVersionsAsync(RetroTool tool, CancellationToken ct = default);

    /// <summary>
    /// Deletes a downloaded version from the local cache.
    /// </summary>
    /// <param name="tool">The retro tool.</param>
    /// <param name="version">The version string to delete.</param>
    /// <param name="ct">A token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    Task DeleteVersionAsync(RetroTool tool, string version, CancellationToken ct = default);

    /// <summary>
    /// Gets the local file system path where a specific version is cached.
    /// </summary>
    /// <param name="tool">The retro tool.</param>
    /// <param name="version">The version string.</param>
    /// <returns>The full path to the cached version directory.</returns>
    string GetVersionPath(RetroTool tool, string version);
}
