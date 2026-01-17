using NoVidiaApp.Core.Models;

namespace NoVidiaApp.Core.Services;

/// <summary>
/// Defines a contract for platform-specific game discovery services.
/// </summary>
/// <remarks>
/// Implementations of this interface handle the detection of games installed via specific 
/// storefronts like Steam, Epic Games Store, or GOG Galaxy.
/// </remarks>
public interface IGameScanner
{
    /// <summary>
    /// Gets the name of the gaming platform this scanner supports (e.g., "Steam").
    /// </summary>
    string Platform { get; }

    /// <summary>
    /// Scans the system for games installed through the supported platform.
    /// </summary>
    /// <param name="ct">A token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains a read-only list of <see cref="DetectedGame"/> objects.</returns>
    Task<IReadOnlyList<DetectedGame>> ScanAsync(CancellationToken ct = default);
}
