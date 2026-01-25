#nullable enable

namespace NoVidiaApp.Core.Models.Retro;

/// <summary>
/// Represents the current state of a retro tool installation for a specific game.
/// </summary>
public sealed record RetroToolState
{
    /// <summary>
    /// The full path to the game executable.
    /// </summary>
    public required string GamePath { get; init; }

    /// <summary>
    /// The retro tool that is installed.
    /// </summary>
    public required RetroTool Tool { get; init; }

    /// <summary>
    /// The version of the installed tool.
    /// </summary>
    public required string Version { get; init; }

    /// <summary>
    /// List of DLL files that were injected.
    /// </summary>
    public required IReadOnlyList<string> InstalledDlls { get; init; }

    /// <summary>
    /// Path to the tool's configuration file (if applicable).
    /// </summary>
    public string? ConfigPath { get; init; }

    /// <summary>
    /// List of DLL files that were backed up before injection.
    /// </summary>
    public required IReadOnlyList<string> BackupDlls { get; init; }

    /// <summary>
    /// Manual DirectX version selection if the game's version was ambiguous.
    /// </summary>
    public string? ManualD3DSelection { get; init; }
}
