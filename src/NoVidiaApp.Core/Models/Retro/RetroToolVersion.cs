#nullable enable

namespace NoVidiaApp.Core.Models.Retro;

/// <summary>
/// Represents a specific version of a retro tool (DXVK or dgVoodoo).
/// </summary>
public sealed record RetroToolVersion
{
    /// <summary>
    /// The tool this version belongs to.
    /// </summary>
    public required RetroTool Tool { get; init; }

    /// <summary>
    /// The version string (e.g., "2.3.1" for DXVK, "2.15.1" for dgVoodoo).
    /// </summary>
    public required string Version { get; init; }

    /// <summary>
    /// The processor architecture this version targets.
    /// </summary>
    public required ProcessorArchitecture Architecture { get; init; }

    /// <summary>
    /// The download URL for this version.
    /// </summary>
    public required string DownloadUrl { get; init; }

    /// <summary>
    /// The file size in bytes.
    /// </summary>
    public required long FileSizeBytes { get; init; }

    /// <summary>
    /// The SHA256 hash of the download for integrity verification.
    /// </summary>
    public required string Sha256Hash { get; init; }

    /// <summary>
    /// The release date of this version.
    /// </summary>
    public required DateTime ReleaseDate { get; init; }

    /// <summary>
    /// Whether this version is marked as stable/recommended.
    /// </summary>
    public bool IsStable { get; init; }
}
