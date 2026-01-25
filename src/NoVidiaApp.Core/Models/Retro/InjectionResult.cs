#nullable enable

namespace NoVidiaApp.Core.Models.Retro;

/// <summary>
/// Result of a retro tool injection operation.
/// </summary>
public sealed record InjectionResult
{
    /// <summary>
    /// Whether the injection succeeded.
    /// </summary>
    public required bool Success { get; init; }

    /// <summary>
    /// List of DLL files that were installed.
    /// </summary>
    public required IReadOnlyList<string> InstalledDlls { get; init; }

    /// <summary>
    /// Path to the configuration file created (if applicable).
    /// </summary>
    public string? ConfigPath { get; init; }

    /// <summary>
    /// List of DLL files that were backed up during the operation.
    /// </summary>
    public required IReadOnlyList<string> BackupDlls { get; init; }

    /// <summary>
    /// Error message if the injection failed.
    /// </summary>
    public string? ErrorMessage { get; init; }
}
