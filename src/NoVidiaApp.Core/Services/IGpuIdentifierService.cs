using NoVidiaApp.Core.Models;

namespace NoVidiaApp.Core.Services;

/// <summary>
/// Service for detecting and identifying NVIDIA GPU hardware and system environment.
/// </summary>
/// <remarks>
/// This service provides the necessary hardware and software identifiers required for 
/// driver compatibility checks and hardware-specific feature detection.
/// </remarks>
public interface IGpuIdentifierService
{
    /// <summary>
    /// Scans the system to detect all installed NVIDIA GPUs.
    /// </summary>
    /// <param name="ct">A token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains a read-only list of detected <see cref="GpuInfo"/> objects.</returns>
    Task<IReadOnlyList<GpuInfo>> DetectGpusAsync(CancellationToken ct = default);

    /// <summary>
    /// Retrieves the current operating system details required for NVIDIA driver lookups.
    /// </summary>
    /// <returns>An <see cref="OsInfo"/> object containing OS version and the corresponding NVIDIA OS identifier.</returns>
    OsInfo GetOsInfo();

    /// <summary>
    /// Maps a GPU marketing name to its corresponding NVIDIA product family identifier.
    /// </summary>
    /// <param name="gpuName">The marketing name of the GPU (e.g., "GeForce RTX 4080").</param>
    /// <param name="isNotebook">A value indicating whether the GPU is a mobile/notebook variant.</param>
    /// <returns>The NVIDIA product family ID if a match is found; otherwise, <see langword="null"/>.</returns>
    int? GetProductFamilyId(string gpuName, bool isNotebook);
}
