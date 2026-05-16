namespace NoVidiaApp.Core.Services;

/// <summary>
/// Service for managing the NVIDIA DLSS On-Screen Display (OSD) indicator.
/// </summary>
/// <remarks>
/// This service toggles a hidden NVIDIA driver setting via the Windows Registry 
/// that displays a "DLSS" badge in the corner of games when DLSS is active.
/// </remarks>
public interface IDlssIndicatorService
{
    /// <summary>
    /// Gets a value indicating whether the DLSS on-screen indicator is currently enabled.
    /// </summary>
    bool IsEnabled { get; }

    /// <summary>
    /// Enables the DLSS on-screen indicator for all supported games.
    /// </summary>
    /// <returns><see langword="true"/> if the setting was successfully applied; otherwise, <see langword="false"/>.</returns>
    /// <remarks>This operation typically requires administrative privileges as it modifies HKLM registry keys.</remarks>
    bool Enable();

    /// <summary>
    /// Disables the DLSS on-screen indicator.
    /// </summary>
    /// <returns><see langword="true"/> if the setting was successfully removed; otherwise, <see langword="false"/>.</returns>
    /// <remarks>This operation typically requires administrative privileges.</remarks>
    bool Disable();
}
