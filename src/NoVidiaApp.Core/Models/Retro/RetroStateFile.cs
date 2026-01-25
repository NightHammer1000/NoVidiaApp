#nullable enable

namespace NoVidiaApp.Core.Models.Retro;

/// <summary>
/// Persistent state file for tracking all retro tool installations.
/// Serialized to JSON for durability across application restarts.
/// </summary>
public sealed record RetroStateFile
{
    /// <summary>
    /// Schema version for forward compatibility.
    /// </summary>
    public required int SchemaVersion { get; init; }

    /// <summary>
    /// Dictionary mapping game paths to their retro tool installation states.
    /// </summary>
    public required Dictionary<string, RetroToolState> Entries { get; init; }

    /// <summary>
    /// Index mapping executable filenames to their full paths for quick lookup.
    /// Enables finding all games with a given executable name.
    /// </summary>
    public required Dictionary<string, List<string>> ExeToPathIndex { get; init; }
}
