using System.Diagnostics;
using Microsoft.Extensions.Logging;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using NoVidiaApp.Core.Models;

namespace NoVidiaApp.Core.Services.GameScanners;

/// <summary>
/// Scans for installed Steam games by parsing VDF/ACF manifest files.
/// </summary>
/// <remarks>
/// This scanner locates the Steam installation via the registry path:
/// <c>HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam\InstallPath</c>.
/// It then discovers additional library folders by parsing <c>libraryfolders.vdf</c>
/// and detects games by reading <c>appmanifest_*.acf</c> files in each library's
/// <c>steamapps</c> directory.
/// </remarks>
[SupportedOSPlatform("windows")]
public sealed partial class SteamScanner : IGameScanner
{
    /// <summary>
    /// Gets the platform identifier for this scanner.
    /// </summary>
    public string Platform => "Steam";
    private readonly ILogger<SteamScanner> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="SteamScanner"/> class.
    /// </summary>
    /// <param name="logger">The logger to use for diagnostic messages.</param>
    public SteamScanner(ILogger<SteamScanner> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Asynchronously scans the system for installed Steam games.
    /// </summary>
    /// <param name="ct">A cancellation token to observe while waiting for the task to complete.</param>
    /// <returns>A task that represents the asynchronous scan operation. The task result contains a list of <see cref="DetectedGame"/> objects.</returns>
    public async Task<IReadOnlyList<DetectedGame>> ScanAsync(CancellationToken ct = default)
    {
        var games = new List<DetectedGame>();

        try
        {
            var steamPath = GetSteamInstallPath();
            if (string.IsNullOrEmpty(steamPath) || !Directory.Exists(steamPath))
            {
                return games;
            }

            var steamAppsPath = Path.Combine(steamPath, "steamapps");
            if (!Directory.Exists(steamAppsPath))
            {
                return games;
            }

            // Get all library folders from libraryfolders.vdf
            var libraryFolders = await GetLibraryFoldersAsync(steamAppsPath, ct);
            libraryFolders.Add(steamAppsPath); // Include base steamapps folder

            foreach (var libraryPath in libraryFolders.Distinct())
            {
                ct.ThrowIfCancellationRequested();

                if (!Directory.Exists(libraryPath))
                    continue;

                // Parse all appmanifest_*.acf files in this library
                var manifestFiles = Directory.GetFiles(libraryPath, "appmanifest_*.acf");
                foreach (var manifestFile in manifestFiles)
                {
                    ct.ThrowIfCancellationRequested();

                    var game = await ParseAppManifestAsync(manifestFile, libraryPath, ct);
                    if (game is not null)
                    {
                        games.Add(game);
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error scanning Steam library");
        }

        return games;
    }

    /// <summary>
    /// Reads the Steam installation directory from the registry.
    /// </summary>
    /// <returns>The Steam install path from HKLM\SOFTWARE\Valve\Steam\InstallPath, or null if unavailable.</returns>
    private string? GetSteamInstallPath()
    {
        try
        {
            using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32);
            using var steamKey = hklm.OpenSubKey(@"SOFTWARE\Valve\Steam");
            return steamKey?.GetValue("InstallPath") as string;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to read Steam install path from registry");
            return null;
        }
    }

    /// <summary>
    /// Parses Steam library folders from the libraryfolders.vdf file.
    /// </summary>
    /// <param name="steamAppsPath">The root Steam steamapps directory that contains libraryfolders.vdf.</param>
    /// <param name="ct">Cancellation token for the file read operation.</param>
    /// <returns>List of steamapps directories from each library folder.</returns>
    private async Task<List<string>> GetLibraryFoldersAsync(string steamAppsPath, CancellationToken ct)
    {
        var libraryFolders = new List<string>();
        var vdfPath = Path.Combine(steamAppsPath, "libraryfolders.vdf");

        if (!File.Exists(vdfPath))
            return libraryFolders;

        try
        {
            var content = await File.ReadAllTextAsync(vdfPath, ct);

            // Parse VDF format to extract library paths
            // Format: "path"		"C:\\Program Files\\Steam\\steamapps"
            var pathMatches = PathRegex().Matches(content);
            foreach (Match match in pathMatches)
            {
                var path = match.Groups[1].Value
                    .Replace("\\\\", "\\"); // Unescape backslashes

                var steamApps = Path.Combine(path, "steamapps");
                if (Directory.Exists(steamApps))
                {
                    libraryFolders.Add(steamApps);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error parsing libraryfolders.vdf");
        }

        return libraryFolders;
    }

    /// <summary>
    /// Parses a Steam appmanifest_*.acf file into a detected game entry.
    /// </summary>
    /// <param name="manifestPath">Full path to the appmanifest_*.acf file.</param>
    /// <param name="libraryPath">Steam library steamapps directory that contains the manifest.</param>
    /// <param name="ct">Cancellation token for the file read operation.</param>
    /// <returns>The detected game entry if the manifest represents an installed game; otherwise null.</returns>
    private async Task<DetectedGame?> ParseAppManifestAsync(string manifestPath, string libraryPath, CancellationToken ct)
    {
        try
        {
            var content = await File.ReadAllTextAsync(manifestPath, ct);

            // Extract appid
            var appIdMatch = AppIdRegex().Match(content);
            if (!appIdMatch.Success)
                return null;
            var appId = appIdMatch.Groups[1].Value;

            // Skip certain apps (redistributables, etc.)
            if (appId == "228980") // Steamworks Common Redistributables
                return null;

            // Extract name
            var nameMatch = NameRegex().Match(content);
            if (!nameMatch.Success)
                return null;
            var name = nameMatch.Groups[1].Value;

            // Extract installdir
            var installDirMatch = InstallDirRegex().Match(content);
            if (!installDirMatch.Success)
                return null;
            var installDir = installDirMatch.Groups[1].Value;

            // Check StateFlags to ensure the game is fully installed
            var stateFlagsMatch = StateFlagsRegex().Match(content);
            if (stateFlagsMatch.Success)
            {
                if (int.TryParse(stateFlagsMatch.Groups[1].Value, out var stateFlags))
                {
                    // StateFullyInstalled = 4
                    if ((stateFlags & 4) == 0)
                        return null;
                }
            }

            var fullInstallPath = Path.Combine(libraryPath, "common", installDir);
            if (!Directory.Exists(fullInstallPath))
                return null;

            // Try to find an executable
            var executablePath = FindLikelyExecutable(fullInstallPath, name);

            return new DetectedGame
            {
                Name = name,
                InstallPath = fullInstallPath,
                Platform = "Steam",
                PlatformId = appId,
                ExecutablePath = executablePath
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error parsing manifest {ManifestPath}", manifestPath);
            return null;
        }
    }

    /// <summary>
    /// Attempts to find a likely game executable within the install directory.
    /// </summary>
    /// <param name="installPath">Full installation path of the game.</param>
    /// <param name="gameName">Display name used to prioritize matching executables.</param>
    /// <returns>The most likely executable path, or null when no executables are found.</returns>
    private string? FindLikelyExecutable(string installPath, string gameName)
    {
        try
        {
            // Look for .exe files in the root and one level down
            var exeFiles = Directory.GetFiles(installPath, "*.exe", SearchOption.TopDirectoryOnly)
                .Concat(Directory.GetDirectories(installPath)
                    .Take(5) // Limit subdirectory search
                    .SelectMany(d =>
                    {
                        try
                        {
                            return Directory.GetFiles(d, "*.exe", SearchOption.TopDirectoryOnly);
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning(ex, "Error scanning executables in {Directory}", d);
                            return [];
                        }
                    }))
                .ToList();

            if (exeFiles.Count == 0)
                return null;

            // Prefer executables that match the game name
            var matchingExe = GameScannerHelpers.FindMatchingExecutable(exeFiles, gameName);
            if (matchingExe is not null)
                return matchingExe;

            // Exclude common non-game executables
            var excludePatterns = new[] { "unins", "setup", "redist", "crash", "report", "update", "launcher" };
            var filtered = GameScannerHelpers.FilterExecutables(exeFiles, excludePatterns);

            // Return the first suitable executable or any executable
            return filtered.FirstOrDefault() ?? exeFiles.FirstOrDefault();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error finding executable in {InstallPath}", installPath);
            return null;
        }
    }

    /// <summary>
    /// Matches Steam library folder paths inside libraryfolders.vdf entries.
    /// </summary>
    /// <returns>Regex that captures the path value for each library entry.</returns>
    [GeneratedRegex(@"""path""\s+""([^""]+)""", RegexOptions.IgnoreCase)]
    private static partial Regex PathRegex();

    /// <summary>
    /// Matches the appid field in a Steam appmanifest_*.acf file.
    /// </summary>
    /// <returns>Regex that captures the numeric Steam App ID.</returns>
    [GeneratedRegex(@"""appid""\s+""(\d+)""", RegexOptions.IgnoreCase)]
    private static partial Regex AppIdRegex();

    /// <summary>
    /// Matches the name field in a Steam appmanifest_*.acf file.
    /// </summary>
    /// <returns>Regex that captures the display name value.</returns>
    [GeneratedRegex(@"""name""\s+""([^""]+)""", RegexOptions.IgnoreCase)]
    private static partial Regex NameRegex();

    /// <summary>
    /// Matches the installdir field in a Steam appmanifest_*.acf file.
    /// </summary>
    /// <returns>Regex that captures the install directory name.</returns>
    [GeneratedRegex(@"""installdir""\s+""([^""]+)""", RegexOptions.IgnoreCase)]
    private static partial Regex InstallDirRegex();

    /// <summary>
    /// Matches the StateFlags field in a Steam appmanifest_*.acf file.
    /// </summary>
    /// <returns>Regex that captures the numeric state flags value.</returns>
    [GeneratedRegex(@"""StateFlags""\s+""(\d+)""", RegexOptions.IgnoreCase)]
    private static partial Regex StateFlagsRegex();
}

/// <summary>
/// Helper utilities shared across game scanner implementations.
/// </summary>
internal static class GameScannerHelpers
{
    /// <summary>
    /// Normalizes a filesystem path by standardizing separators and trimming trailing slashes.
    /// </summary>
    /// <param name="path">Path value to normalize.</param>
    /// <returns>Normalized path using backslashes and no trailing separator.</returns>
    internal static string NormalizePath(string path)
    {
        return path.Replace('/', '\\').TrimEnd('\\');
    }

    /// <summary>
    /// Normalizes a string for loose comparison by stripping punctuation and whitespace.
    /// </summary>
    /// <param name="input">Input string to normalize.</param>
    /// <returns>Lowercased, punctuation-free string suitable for matching.</returns>
    internal static string NormalizeForComparison(string input)
    {
        return input.ToLowerInvariant()
            .Replace(" ", "")
            .Replace("-", "")
            .Replace("_", "")
            .Replace(":", "")
            .Replace("'", "");
    }

    /// <summary>
    /// Finds an executable whose filename most closely matches the game name.
    /// </summary>
    /// <param name="executables">Candidate executable paths to compare.</param>
    /// <param name="gameName">Game name used for matching.</param>
    /// <returns>Matching executable path, or null when no match is found.</returns>
    internal static string? FindMatchingExecutable(IEnumerable<string> executables, string gameName)
    {
        var normalizedName = NormalizeForComparison(gameName);
        return executables.FirstOrDefault(exe =>
        {
            var exeName = NormalizeForComparison(Path.GetFileNameWithoutExtension(exe));
            return exeName.Contains(normalizedName) || normalizedName.Contains(exeName);
        });
    }

    /// <summary>
    /// Filters out executables that match known non-game patterns.
    /// </summary>
    /// <param name="executables">Candidate executable paths to filter.</param>
    /// <param name="excludePatterns">Lowercase substrings used to exclude filenames.</param>
    /// <returns>List of executable paths that do not match excluded patterns.</returns>
    internal static List<string> FilterExecutables(IEnumerable<string> executables, IReadOnlyList<string> excludePatterns)
    {
        return executables.Where(exe =>
        {
            var name = Path.GetFileNameWithoutExtension(exe).ToLowerInvariant();
            return !excludePatterns.Any(pattern => name.Contains(pattern));
        }).ToList();
    }
}
