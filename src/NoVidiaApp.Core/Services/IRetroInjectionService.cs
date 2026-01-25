#nullable enable

using NoVidiaApp.Core.Models.Retro;

namespace NoVidiaApp.Core.Services;

/// <summary>
/// Service for injecting and managing retro tools in game executables.
/// Handles analysis, injection, removal, and state tracking.
/// </summary>
public interface IRetroInjectionService
{
    /// <summary>
    /// Analyzes a game executable to determine compatibility with retro tool injection.
    /// </summary>
    /// <param name="exePath">The full path to the game executable.</param>
    /// <param name="tool">The retro tool to analyze compatibility for.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the analysis result.</returns>
    Task<InjectionAnalysis> AnalyzeGameAsync(string exePath, RetroTool tool);

    /// <summary>
    /// Injects a retro tool into a game executable.
    /// </summary>
    /// <param name="exePath">The full path to the game executable.</param>
    /// <param name="tool">The retro tool to inject.</param>
    /// <param name="version">The version of the tool to inject.</param>
    /// <param name="settings">Tool-specific configuration settings (DxvkSettings or DgVoodooSettings).</param>
    /// <param name="conflictResolution">Strategy for handling DLL conflicts.</param>
    /// <param name="manualD3DSelection">Optional manual DirectX version selection if auto-detection was ambiguous.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the injection result.</returns>
    Task<InjectionResult> InjectAsync(string exePath, RetroTool tool, string version, object settings, ConflictResolution conflictResolution, string? manualD3DSelection = null);

    /// <summary>
    /// Removes a retro tool from a game executable.
    /// </summary>
    /// <param name="exePath">The full path to the game executable.</param>
    /// <param name="scope">The scope of cleanup to perform.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    Task RemoveAsync(string exePath, CleanupScope scope);

    /// <summary>
    /// Retrieves the current installation status of a retro tool for a game.
    /// </summary>
    /// <param name="exePath">The full path to the game executable.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains the tool state, or null if no tool is installed.</returns>
    Task<RetroToolState?> GetStatusAsync(string exePath);

    /// <summary>
    /// Finds all known game paths that use a specific executable filename.
    /// Useful for discovering all installations of a game across different directories.
    /// </summary>
    /// <param name="exeFilename">The executable filename (e.g., "game.exe").</param>
    /// <returns>A read-only list of full paths to games with this executable name.</returns>
    IReadOnlyList<string> FindKnownPathsForExe(string exeFilename);
}
