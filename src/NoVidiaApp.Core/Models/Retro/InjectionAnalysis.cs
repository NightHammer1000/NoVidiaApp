#nullable enable

namespace NoVidiaApp.Core.Models.Retro;

/// <summary>
/// Analysis result of a game executable for retro tool injection compatibility.
/// </summary>
public sealed record InjectionAnalysis
{
    /// <summary>
    /// The full path to the game executable being analyzed.
    /// </summary>
    public required string GamePath { get; init; }

    /// <summary>
    /// The processor architecture (bitness) of the game executable.
    /// </summary>
    public required ProcessorArchitecture Bitness { get; init; }

    /// <summary>
    /// Detected DirectX versions that the game uses.
    /// </summary>
    public required IReadOnlyList<string> DetectedD3DVersions { get; init; }

    /// <summary>
    /// DLL files that would conflict with the retro tool injection.
    /// </summary>
    public required IReadOnlyList<string> ConflictingDlls { get; init; }

    /// <summary>
    /// Whether the analysis detected conflicts requiring resolution strategy.
    /// </summary>
    public required bool RequiresConflictResolution { get; init; }

    /// <summary>
    /// Whether this is a UWP (Universal Windows Platform) game.
    /// </summary>
    public required bool IsUwpGame { get; init; }

    /// <summary>
    /// Warning messages from the analysis (e.g., "Game uses D3D 12, DXVK may not work").
    /// </summary>
    public required IReadOnlyList<string> Warnings { get; init; }

    /// <summary>
    /// Whether dinput8.dll exists in the game directory.
    /// </summary>
    public required bool Dinput8Exists { get; init; }
}
