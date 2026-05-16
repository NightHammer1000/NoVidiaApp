namespace NoVidiaApp.Core.Models;

/// <summary>
/// Progress information for driver download.
/// </summary>
public sealed record DownloadProgress
{
    /// <summary>Bytes downloaded so far.</summary>
    public required long BytesDownloaded { get; init; }

    /// <summary>Total bytes to download.</summary>
    public required long TotalBytes { get; init; }

    /// <summary>Percentage complete (0-100).</summary>
    public double PercentComplete => TotalBytes > 0 ? (BytesDownloaded / (double)TotalBytes) * 100 : 0;

    /// <summary>Current download state.</summary>
    public required DownloadState State { get; init; }

    /// <summary>Error message if state is Failed.</summary>
    public string? ErrorMessage { get; init; }

    /// <summary>Gets the downloaded size formatted for display.</summary>
    public string BytesDownloadedFormatted => FormatBytes(BytesDownloaded);

    /// <summary>Gets the total size formatted for display.</summary>
    public string TotalBytesFormatted => FormatBytes(TotalBytes);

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

/// <summary>
/// State of a driver download operation.
/// </summary>
public enum DownloadState
{
    /// <summary>Download has not started.</summary>
    NotStarted,

    /// <summary>Download is in progress.</summary>
    Downloading,

    /// <summary>Download completed successfully.</summary>
    Completed,

    /// <summary>Download failed.</summary>
    Failed,

    /// <summary>Download was cancelled by user.</summary>
    Cancelled
}
