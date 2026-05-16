using System.Diagnostics;
using System.Runtime.Versioning;
using System.Text.Json;
using NoVidiaApp.Core.Models;

namespace NoVidiaApp.Core.Services.GameScanners;

/// <summary>
/// Scans for installed Epic Games Store games by parsing manifest files.
/// </summary>
/// <remarks>
/// This scanner detects games by parsing <c>.item</c> manifest files located in:
/// <c>%ProgramData%\Epic\EpicGamesLauncher\Data\Manifests</c>.
/// It filters out entries that are not categorized as games or are identified as DLC.
/// </remarks>
[SupportedOSPlatform("windows")]
public sealed class EpicScanner : IGameScanner
{
    /// <summary>
    /// Gets the platform identifier for this scanner.
    /// </summary>
    public string Platform => "Epic";

    /// <summary>
    /// Asynchronously scans the system for installed Epic Games Store games.
    /// </summary>
    /// <param name="ct">A cancellation token to observe while waiting for the task to complete.</param>
    /// <returns>A task that represents the asynchronous scan operation. The task result contains a list of <see cref="DetectedGame"/> objects.</returns>
    public async Task<IReadOnlyList<DetectedGame>> ScanAsync(CancellationToken ct = default)
    {
        var games = new List<DetectedGame>();

        try
        {
            var manifestsPath = GetManifestsPath();
            if (string.IsNullOrEmpty(manifestsPath) || !Directory.Exists(manifestsPath))
            {
                return games;
            }

            var manifestFiles = Directory.GetFiles(manifestsPath, "*.item");
            foreach (var manifestFile in manifestFiles)
            {
                ct.ThrowIfCancellationRequested();

                var game = await ParseManifestAsync(manifestFile, ct);
                if (game is not null)
                {
                    games.Add(game);
                }
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[EpicScanner] Error scanning Epic Games library: {ex.Message}");
        }

        return games;
    }

    /// <summary>
    /// Gets the Epic Games Launcher manifests directory under ProgramData.
    /// </summary>
    /// <returns>Full path to %ProgramData%\Epic\EpicGamesLauncher\Data\Manifests, or null if missing.</returns>
    private static string? GetManifestsPath()
    {
        var programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        var manifestsPath = Path.Combine(programData, "Epic", "EpicGamesLauncher", "Data", "Manifests");
        return Directory.Exists(manifestsPath) ? manifestsPath : null;
    }

    /// <summary>
    /// Parses an Epic Games Store manifest (.item) file into a detected game entry.
    /// </summary>
    /// <param name="manifestPath">Full path to the .item manifest JSON file.</param>
    /// <param name="ct">Cancellation token for the file read operation.</param>
    /// <returns>The detected game entry if the manifest represents an installed game; otherwise null.</returns>
    private static async Task<DetectedGame?> ParseManifestAsync(string manifestPath, CancellationToken ct)
    {
        try
        {
            var json = await File.ReadAllTextAsync(manifestPath, ct);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            // Check if this is a game (not DLC or other content)
            if (root.TryGetProperty("AppCategories", out var categories))
            {
                var isGame = false;
                foreach (var category in categories.EnumerateArray())
                {
                    if (category.GetString()?.Equals("games", StringComparison.OrdinalIgnoreCase) == true)
                    {
                        isGame = true;
                        break;
                    }
                }
                if (!isGame)
                    return null;
            }

            // Check that this is the base game, not DLC
            var appName = root.TryGetProperty("AppName", out var appNameProp) 
                ? appNameProp.GetString() 
                : null;
            var mainGameAppName = root.TryGetProperty("MainGameAppName", out var mainProp) 
                ? mainProp.GetString() 
                : null;
            
            if (!string.IsNullOrEmpty(mainGameAppName) && appName != mainGameAppName)
                return null; // This is DLC

            // Get required properties
            var displayName = root.TryGetProperty("DisplayName", out var nameProp)
                ? nameProp.GetString()
                : null;

            var installLocation = root.TryGetProperty("InstallLocation", out var locationProp)
                ? locationProp.GetString()
                : null;

            if (string.IsNullOrEmpty(displayName) || string.IsNullOrEmpty(installLocation))
                return null;

            if (!Directory.Exists(installLocation))
                return null;

            // Get optional properties
            var catalogItemId = root.TryGetProperty("CatalogItemId", out var catalogProp)
                ? catalogProp.GetString()
                : null;

            var launchExecutable = root.TryGetProperty("LaunchExecutable", out var execProp)
                ? execProp.GetString()
                : null;

            string? executablePath = null;
            if (!string.IsNullOrEmpty(launchExecutable))
            {
                var fullPath = Path.Combine(installLocation, launchExecutable);
                if (File.Exists(fullPath))
                {
                    executablePath = fullPath;
                }
            }

            return new DetectedGame
            {
                Name = displayName,
                InstallPath = GameScannerHelpers.NormalizePath(installLocation),
                Platform = "Epic",
                PlatformId = catalogItemId,
                ExecutablePath = executablePath
            };
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[EpicScanner] Error parsing manifest {manifestPath}: {ex.Message}");
            return null;
        }
    }

}
