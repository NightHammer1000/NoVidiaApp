namespace NoVidiaApp.Core.Models;

/// <summary>
/// Full profile representation with all settings and applications.
/// Loaded on demand when a profile is selected for editing.
/// </summary>
public sealed record ProfileDetails
{
    /// <summary>
    /// The profile name (usually the game name or "Base Profile" for global).
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Whether this is a predefined NVIDIA profile.
    /// </summary>
    public required bool IsPredefined { get; init; }

    /// <summary>
    /// Whether this is the global (base) profile.
    /// </summary>
    public required bool IsGlobal { get; init; }

    /// <summary>
    /// The executable paths associated with this profile.
    /// </summary>
    public required IReadOnlyList<string> Applications { get; init; }

    /// <summary>
    /// The settings in this profile.
    /// </summary>
    public required IReadOnlyList<SettingState> Settings { get; init; }
}
