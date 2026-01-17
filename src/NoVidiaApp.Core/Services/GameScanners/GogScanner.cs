using System.Diagnostics;
using System.Runtime.Versioning;
using Microsoft.Win32;
using NoVidiaApp.Core.Models;

namespace NoVidiaApp.Core.Services.GameScanners;

/// <summary>
/// Scans for installed GOG games by reading the Windows registry.
/// </summary>
/// <remarks>
/// This scanner detects games by enumerating subkeys in:
/// <c>HKEY_LOCAL_MACHINE\SOFTWARE\GOG.com\Games</c> (32-bit registry view).
/// It skips entries identified as DLC and attempts to resolve the game executable
/// from the provided path or by searching the installation directory.
/// </remarks>
[SupportedOSPlatform("windows")]
public sealed class GogScanner : IGameScanner
{
    /// <summary>
    /// Gets the platform identifier for this scanner.
    /// </summary>
    public string Platform => "GOG";

    /// <summary>
    /// Asynchronously scans the system for installed GOG games.
    /// </summary>
    /// <param name="ct">A cancellation token to observe while waiting for the task to complete.</param>
    /// <returns>A task that represents the asynchronous scan operation. The task result contains a list of <see cref="DetectedGame"/> objects.</returns>
    public Task<IReadOnlyList<DetectedGame>> ScanAsync(CancellationToken ct = default)
    {
        var games = new List<DetectedGame>();

        try
        {
            using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32);
            using var gamesKey = hklm.OpenSubKey(@"SOFTWARE\GOG.com\Games");

            if (gamesKey is null)
            {
                return Task.FromResult<IReadOnlyList<DetectedGame>>(games);
            }

            foreach (var subKeyName in gamesKey.GetSubKeyNames())
            {
                ct.ThrowIfCancellationRequested();

                using var gameKey = gamesKey.OpenSubKey(subKeyName);
                if (gameKey is null)
                    continue;

                var game = ParseGameKey(gameKey, subKeyName);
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
            Debug.WriteLine($"[GogScanner] Error scanning GOG registry: {ex.Message}");
        }

        return Task.FromResult<IReadOnlyList<DetectedGame>>(games);
    }

    /// <summary>
    /// Parses a GOG registry game key into a detected game entry.
    /// </summary>
    /// <param name="gameKey">Registry key under HKLM\SOFTWARE\GOG.com\Games for a specific game.</param>
    /// <param name="subKeyName">Registry subkey name used as a fallback identifier.</param>
    /// <returns>The detected game entry if the key represents an installed game; otherwise null.</returns>
    private static DetectedGame? ParseGameKey(RegistryKey gameKey, string subKeyName)
    {
        try
        {
            var gameId = gameKey.GetValue("gameID") as string ?? subKeyName;
            var gameName = gameKey.GetValue("gameName") as string;
            var gamePath = gameKey.GetValue("path") as string;
            var exePath = gameKey.GetValue("exe") as string;

            // Skip DLC entries (they have a "dependsOn" value)
            var dependsOn = gameKey.GetValue("dependsOn") as string;
            if (!string.IsNullOrEmpty(dependsOn))
                return null;

            if (string.IsNullOrEmpty(gameName) || string.IsNullOrEmpty(gamePath))
                return null;

            if (!Directory.Exists(gamePath))
                return null;

            string? executablePath = null;
            if (!string.IsNullOrEmpty(exePath))
            {
                // The exe value may be just the filename or a full path
                if (Path.IsPathRooted(exePath) && File.Exists(exePath))
                {
                    executablePath = exePath;
                }
                else
                {
                    var fullPath = Path.Combine(gamePath, exePath);
                    if (File.Exists(fullPath))
                    {
                        executablePath = fullPath;
                    }
                }
            }

            // If no executable was specified, try to find one
            if (string.IsNullOrEmpty(executablePath))
            {
                executablePath = FindExecutable(gamePath, gameName);
            }

            return new DetectedGame
            {
                Name = gameName,
                InstallPath = GameScannerHelpers.NormalizePath(gamePath),
                Platform = "GOG",
                PlatformId = gameId,
                ExecutablePath = executablePath
            };
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[GogScanner] Error parsing registry key {subKeyName}: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// Attempts to locate a likely GOG game executable in the install directory.
    /// </summary>
    /// <param name="installPath">Full installation path read from HKLM\SOFTWARE\GOG.com\Games.</param>
    /// <param name="gameName">Display name used to prioritize matching executables.</param>
    /// <returns>The most likely executable path, or null when no executables are found.</returns>
    private static string? FindExecutable(string installPath, string gameName)
    {
        try
        {
            // Look for .exe files in the root directory
            var exeFiles = Directory.GetFiles(installPath, "*.exe", SearchOption.TopDirectoryOnly);
            
            if (exeFiles.Length == 0)
                return null;

            // Exclude common non-game executables
            var excludePatterns = new[] { "unins", "setup", "redist", "crash", "report", "update", "gog", "galaxy" };
            var filtered = GameScannerHelpers.FilterExecutables(exeFiles, excludePatterns);

            // Prefer executables that match the game name
            var matchingExe = GameScannerHelpers.FindMatchingExecutable(filtered, gameName);

            return matchingExe ?? filtered.FirstOrDefault() ?? exeFiles.FirstOrDefault();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[GogScanner] Error finding executable in {installPath}: {ex.Message}");
            return null;
        }
    }

}
