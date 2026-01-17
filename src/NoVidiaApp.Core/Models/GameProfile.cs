namespace NoVidiaApp.Core.Models;

/// <summary>
/// Represents a game profile with its settings.
/// </summary>
public sealed class GameProfile
{
    /// <summary>
    /// The profile name (usually the game name).
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Whether this is a predefined NVIDIA profile.
    /// </summary>
    public bool IsPredefined { get; init; }

    /// <summary>
    /// The executable paths associated with this profile.
    /// </summary>
    public IReadOnlyList<string> Applications { get; init; } = [];

    /// <summary>
    /// The settings in this profile.
    /// </summary>
    public IReadOnlyList<SettingState> Settings { get; init; } = [];

    /// <summary>
    /// Number of settings that have been modified from default.
    /// </summary>
    public int ModifiedSettingsCount => Settings.Count(s => s.IsModified);
}
