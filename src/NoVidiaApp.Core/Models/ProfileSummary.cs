namespace NoVidiaApp.Core.Models;

/// <summary>
/// Lightweight profile representation for list display.
/// Contains only essential metadata needed for profile listing.
/// </summary>
public sealed record ProfileSummary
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
    /// The detected library platform for this profile ("Steam", "Epic", "GOG"),
    /// or <see langword="null"/> if the profile was not matched against any scanner.
    /// </summary>
    public string? Platform { get; init; }
}
