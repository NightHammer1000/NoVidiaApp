namespace NoVidiaApp.Core.Models;

/// <summary>
/// Information about an available driver update.
/// </summary>
public sealed record DriverUpdateInfo
{
    /// <summary>Driver version string (e.g., "566.14").</summary>
    public required string Version { get; init; }

    /// <summary>Download URL for the driver package.</summary>
    public required string DownloadUrl { get; init; }

    /// <summary>File size in bytes.</summary>
    public required long FileSizeBytes { get; init; }

    /// <summary>Release date.</summary>
    public required DateTimeOffset ReleaseDate { get; init; }

    /// <summary>Release notes HTML.</summary>
    public string? ReleaseNotes { get; init; }

    /// <summary>URL to PDF release notes.</summary>
    public string? PdfReleaseNotesUrl { get; init; }

    /// <summary>Driver type: "Game Ready Driver" or "Studio Driver".</summary>
    public required string DriverType { get; init; }

    /// <summary>Platform: "Desktop" or "Notebook".</summary>
    public required string Platform { get; init; }

    /// <summary>Whether update is available (newer than installed).</summary>
    public bool IsUpdateAvailable { get; init; }

    /// <summary>Currently installed version for comparison.</summary>
    public string? InstalledVersion { get; init; }

    /// <summary>Gets the file size formatted for display (e.g., "650.5 MB").</summary>
    public string FileSizeFormatted => FormatBytes(FileSizeBytes);

    private static string FormatBytes(long bytes)
    {
        const double mb = 1024 * 1024;
        const double gb = mb * 1024;

        return bytes switch
        {
            >= (long)gb => $"{bytes / gb:F2} GB",
            >= (long)mb => $"{bytes / mb:F1} MB",
            _ => $"{bytes / 1024.0:F0} KB"
        };
    }
}
