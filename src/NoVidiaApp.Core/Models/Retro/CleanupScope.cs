#nullable enable

namespace NoVidiaApp.Core.Models.Retro;

/// <summary>
/// Scope of cleanup when removing a retro tool from a game.
/// </summary>
public enum CleanupScope
{
    /// <summary>
    /// Remove only the injected DLLs, leave configuration files.
    /// </summary>
    DllsOnly,

    /// <summary>
    /// Remove DLLs and configuration files, but preserve backups.
    /// </summary>
    DllsAndConfig,

    /// <summary>
    /// Complete removal including backups.
    /// </summary>
    Complete
}
