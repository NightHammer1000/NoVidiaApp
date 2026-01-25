#nullable enable

namespace NoVidiaApp.Core.Models.Retro;

/// <summary>
/// Strategy for resolving DLL conflicts when injecting retro tools.
/// </summary>
public enum ConflictResolution
{
    /// <summary>
    /// Abort the injection if conflicts are detected.
    /// </summary>
    Abort,

    /// <summary>
    /// Backup conflicting DLLs and proceed with injection.
    /// </summary>
    BackupAndReplace,

    /// <summary>
    /// Overwrite conflicting DLLs without backup.
    /// </summary>
    Overwrite
}
