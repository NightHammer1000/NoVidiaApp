namespace NoVidiaApp.Core.Models;

/// <summary>
/// Represents a game detected from a platform library (Steam, Epic, GOG).
/// </summary>
public sealed record DetectedGame
{
    /// <summary>
    /// The display name of the game.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The installation directory path.
    /// </summary>
    public required string InstallPath { get; init; }

    /// <summary>
    /// The platform this game was detected from ("Steam", "Epic", "GOG").
    /// </summary>
    public required string Platform { get; init; }

    /// <summary>
    /// The path to the main executable, if detected.
    /// </summary>
    public string? ExecutablePath { get; init; }

    /// <summary>
    /// The platform-specific identifier (Steam AppId, Epic CatalogId, GOG GameId).
    /// </summary>
    public string? PlatformId { get; init; }
}
