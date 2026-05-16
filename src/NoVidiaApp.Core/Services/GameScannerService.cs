using NoVidiaApp.Core.Models;

namespace NoVidiaApp.Core.Services;

/// <summary>
/// Service that aggregates game detection from multiple platform scanners.
/// </summary>
/// <param name="scanners">Collection of platform-specific scanners to use.</param>
/// <remarks>
/// This service coordinates multiple <see cref="IGameScanner"/> implementations to find games
/// across different launchers like Steam, Epic, and GOG.
/// </remarks>
public sealed class GameScannerService(IEnumerable<IGameScanner> scanners)
{
    private readonly IEnumerable<IGameScanner> _scanners = scanners ?? throw new ArgumentNullException(nameof(scanners));

/// <summary>
/// Scans all platforms for installed games.
/// </summary>
/// <param name="ct">Cancellation token.</param>
/// <returns>Combined list of all detected games from all platforms.</returns>
public async Task<IReadOnlyList<DetectedGame>> ScanAllAsync(CancellationToken ct = default)
{
    var scanTasks = _scanners.Select(scanner => ScanSafeAsync(scanner, ct));
    var results = await Task.WhenAll(scanTasks);

    return results.SelectMany(g => g).ToList();
}

/// <summary>
/// Executes a scanner while isolating failures from other scanners.
/// </summary>
/// <param name="scanner">Scanner instance to execute.</param>
/// <param name="ct">Cancellation token.</param>
/// <returns>Detected games from the scanner, or an empty collection on failure.</returns>
private static async Task<IEnumerable<DetectedGame>> ScanSafeAsync(IGameScanner scanner, CancellationToken ct)
{
    if (ct.IsCancellationRequested) return new List<DetectedGame>();

    try
    {
        return await scanner.ScanAsync(ct);
    }
    catch (OperationCanceledException)
    {
        // Propagate cancellation
        throw;
    }
    catch (Exception)
    {
        // Log error but suppress to allow other scanners to complete
        // Note: We don't have logger here currently, but individual scanners should log internally
        return new List<DetectedGame>();
    }
}

/// <summary>
/// Scans a specific platform for installed games.
/// </summary>
/// <param name="platform">The platform name to scan (e.g., "Steam", "Epic", "GOG").</param>
/// <param name="ct">Cancellation token.</param>
/// <returns>List of detected games from the specified platform.</returns>
public async Task<IReadOnlyList<DetectedGame>> ScanPlatformAsync(string platform, CancellationToken ct = default)
{
    var scanner = _scanners.FirstOrDefault(s =>
        s.Platform.Equals(platform, StringComparison.OrdinalIgnoreCase));

    if (scanner is null)
    {
        return new List<DetectedGame>();
    }

    return await scanner.ScanAsync(ct);
}

/// <summary>
/// Gets the list of available platform scanners.
/// </summary>
/// <returns>List of platform names that can be scanned.</returns>
public IReadOnlyList<string> GetAvailablePlatforms()
{
    return _scanners.Select(s => s.Platform).ToList();
}
}
