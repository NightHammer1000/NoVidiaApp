#nullable enable

using System.Formats.Tar;
using System.IO.Compression;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using NoVidiaApp.Core.Models;
using NoVidiaApp.Core.Models.Retro;

namespace NoVidiaApp.Core.Services;

/// <summary>
/// Service for managing retro tool versions (DXVK, dgVoodoo2).
/// Handles downloading from GitHub Releases, caching, and version management.
/// </summary>
public sealed class RetroToolService : IRetroToolService
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<RetroToolService> _logger;
    private readonly string _basePath;

    // GitHub API endpoints (public, no auth required)
    private const string DxvkReleasesUrl = "https://api.github.com/repos/doitsujin/dxvk/releases";
    private const string DgVoodooReleasesUrl = "https://api.github.com/repos/dege-diosg/dgVoodoo2/releases";

    // Cache for version lists (5-minute TTL)
    private readonly Dictionary<RetroTool, (DateTime FetchedAt, IReadOnlyList<RetroToolVersion> Versions)> _versionCache = new();
    private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Initializes a new instance of the <see cref="RetroToolService"/> class.
    /// </summary>
    /// <param name="httpClientFactory">Factory for creating HTTP clients.</param>
    /// <param name="logger">Logger for event and error tracking.</param>
    /// <param name="basePath">Optional base path override for testing. Defaults to LocalApplicationData.</param>
    public RetroToolService(
        IHttpClientFactory httpClientFactory,
        ILogger<RetroToolService> logger,
        string? basePath = null)
    {
        _httpClient = httpClientFactory.CreateClient("RetroTools");
        _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("NoVidiaApp/1.0");
        _logger = logger;
        _basePath = basePath ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<RetroToolVersion>> GetAvailableVersionsAsync(
        RetroTool tool,
        CancellationToken ct = default)
    {
        // Check cache first
        if (_versionCache.TryGetValue(tool, out var cached) &&
            DateTime.UtcNow - cached.FetchedAt < CacheTtl)
        {
            return cached.Versions;
        }

        var url = tool switch
        {
            RetroTool.Dxvk => DxvkReleasesUrl,
            RetroTool.DgVoodoo => DgVoodooReleasesUrl,
            _ => throw new ArgumentOutOfRangeException(nameof(tool))
        };

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Accept.ParseAdd("application/vnd.github+json");

            using var response = await _httpClient.SendAsync(request, ct);

            if (response.StatusCode == System.Net.HttpStatusCode.Forbidden ||
                response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
            {
                _logger.LogWarning("GitHub API rate limit reached. Please try again later.");
                throw new InvalidOperationException("GitHub API rate limit reached. Please try again in a few minutes.");
            }

            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync(ct);
            var versions = ParseGitHubReleases(tool, json);

            // Update cache
            _versionCache[tool] = (DateTime.UtcNow, versions);

            return versions;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Failed to fetch {Tool} releases from GitHub", tool);
            throw;
        }
    }

    /// <inheritdoc />
    public async Task DownloadVersionAsync(
        RetroToolVersion version,
        IProgress<DownloadProgress>? progress = null,
        CancellationToken ct = default)
    {
        var destPath = GetVersionPath(version.Tool, version.Version);
        Directory.CreateDirectory(destPath);

        var tempFile = Path.Combine(Path.GetTempPath(), $"retrotool_{Guid.NewGuid():N}");

        try
        {
            // Download the archive
            using var response = await _httpClient.GetAsync(
                version.DownloadUrl,
                HttpCompletionOption.ResponseHeadersRead,
                ct);

            response.EnsureSuccessStatusCode();

            var totalBytes = response.Content.Headers.ContentLength ?? version.FileSizeBytes;
            var bytesRead = 0L;

            await using var contentStream = await response.Content.ReadAsStreamAsync(ct);
            await using var fileStream = new FileStream(
                tempFile, FileMode.Create, FileAccess.Write, FileShare.None,
                bufferSize: 65536, useAsync: true);

            var buffer = new byte[65536];
            int read;

            while ((read = await contentStream.ReadAsync(buffer, ct)) > 0)
            {
                await fileStream.WriteAsync(buffer.AsMemory(0, read), ct);
                bytesRead += read;

                progress?.Report(new DownloadProgress
                {
                    BytesDownloaded = bytesRead,
                    TotalBytes = totalBytes,
                    State = DownloadState.Downloading
                });
            }

            await fileStream.FlushAsync(ct);
            fileStream.Close();

            // Extract based on tool type
            if (version.Tool == RetroTool.Dxvk)
            {
                await ExtractTarGzAsync(tempFile, destPath, ct);
            }
            else
            {
                await ExtractZipAsync(tempFile, destPath, ct);
            }

            progress?.Report(new DownloadProgress
            {
                BytesDownloaded = bytesRead,
                TotalBytes = totalBytes,
                State = DownloadState.Completed
            });
        }
        catch (OperationCanceledException)
        {
            progress?.Report(new DownloadProgress
            {
                BytesDownloaded = 0,
                TotalBytes = version.FileSizeBytes,
                State = DownloadState.Cancelled
            });

            // Cleanup
            SafeDeleteDirectory(destPath);
            throw;
        }
        catch (Exception ex)
        {
            progress?.Report(new DownloadProgress
            {
                BytesDownloaded = 0,
                TotalBytes = version.FileSizeBytes,
                State = DownloadState.Failed,
                ErrorMessage = ex.Message
            });

            // Cleanup
            SafeDeleteDirectory(destPath);
            throw;
        }
        finally
        {
            SafeDeleteFile(tempFile);
        }
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<RetroToolVersion>> GetDownloadedVersionsAsync(
        RetroTool tool,
        CancellationToken ct = default)
    {
        var toolPath = GetToolBasePath(tool);
        var result = new List<RetroToolVersion>();

        if (!Directory.Exists(toolPath))
            return Task.FromResult<IReadOnlyList<RetroToolVersion>>(result);

        foreach (var versionDir in Directory.GetDirectories(toolPath))
        {
            var versionName = Path.GetFileName(versionDir);

            // Verify it's a valid download by checking for expected structure
            var isValid = tool switch
            {
                RetroTool.Dxvk => Directory.Exists(Path.Combine(versionDir, "x64")) ||
                                  Directory.Exists(Path.Combine(versionDir, "x32")),
                RetroTool.DgVoodoo => Directory.Exists(Path.Combine(versionDir, "MS")),
                _ => false
            };

            if (isValid)
            {
                result.Add(new RetroToolVersion
                {
                    Tool = tool,
                    Version = versionName,
                    Architecture = ProcessorArchitecture.X64, // Default, actual arch determined at injection
                    DownloadUrl = "", // Not needed for local versions
                    FileSizeBytes = 0,
                    Sha256Hash = "",
                    ReleaseDate = Directory.GetCreationTimeUtc(versionDir)
                });
            }
        }

        return Task.FromResult<IReadOnlyList<RetroToolVersion>>(result);
    }

    /// <inheritdoc />
    public Task DeleteVersionAsync(RetroTool tool, string version, CancellationToken ct = default)
    {
        var versionPath = GetVersionPath(tool, version);

        if (Directory.Exists(versionPath))
        {
            Directory.Delete(versionPath, recursive: true);
            _logger.LogInformation("Deleted {Tool} version {Version}", tool, version);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public string GetVersionPath(RetroTool tool, string version)
    {
        var toolName = tool switch
        {
            RetroTool.Dxvk => "dxvk",
            RetroTool.DgVoodoo => "dgvoodoo2",
            _ => throw new ArgumentOutOfRangeException(nameof(tool))
        };

        return Path.Combine(_basePath, "RetroTools", toolName, version);
    }

    #region Private Methods

    private string GetToolBasePath(RetroTool tool)
    {
        var toolName = tool switch
        {
            RetroTool.Dxvk => "dxvk",
            RetroTool.DgVoodoo => "dgvoodoo2",
            _ => throw new ArgumentOutOfRangeException(nameof(tool))
        };

        return Path.Combine(_basePath, "RetroTools", toolName);
    }

    private IReadOnlyList<RetroToolVersion> ParseGitHubReleases(RetroTool tool, string json)
    {
        var result = new List<RetroToolVersion>();

        using var doc = JsonDocument.Parse(json);
        var releases = doc.RootElement;

        foreach (var release in releases.EnumerateArray())
        {
            var tagName = release.GetProperty("tag_name").GetString() ?? "";
            var publishedAt = release.TryGetProperty("published_at", out var pubProp)
                ? DateTime.Parse(pubProp.GetString() ?? DateTime.UtcNow.ToString("O"))
                : DateTime.UtcNow;
            var isPrerelease = release.TryGetProperty("prerelease", out var preProp) && preProp.GetBoolean();

            if (!release.TryGetProperty("assets", out var assets))
                continue;

            foreach (var asset in assets.EnumerateArray())
            {
                var name = asset.GetProperty("name").GetString() ?? "";
                var downloadUrl = asset.GetProperty("browser_download_url").GetString() ?? "";
                var size = asset.TryGetProperty("size", out var sizeProp) ? sizeProp.GetInt64() : 0;

                // Apply asset selection rules
                if (!IsValidAsset(tool, name))
                    continue;

                result.Add(new RetroToolVersion
                {
                    Tool = tool,
                    Version = tagName,
                    Architecture = ProcessorArchitecture.X64, // Both tools include both architectures
                    DownloadUrl = downloadUrl,
                    FileSizeBytes = size,
                    Sha256Hash = "", // GitHub doesn't provide this in releases API
                    ReleaseDate = publishedAt,
                    IsStable = !isPrerelease
                });

                // Only take first valid asset per release
                break;
            }
        }

        return result;
    }

    private static bool IsValidAsset(RetroTool tool, string assetName)
    {
        return tool switch
        {
            // DXVK: Match dxvk-*.tar.gz, exclude *-native*
            RetroTool.Dxvk => assetName.StartsWith("dxvk-", StringComparison.OrdinalIgnoreCase) &&
                              assetName.EndsWith(".tar.gz", StringComparison.OrdinalIgnoreCase) &&
                              !assetName.Contains("-native", StringComparison.OrdinalIgnoreCase),

            // dgVoodoo2: Match dgVoodoo2_*.zip, exclude *_dbg.zip and *_dev*.zip
            RetroTool.DgVoodoo => assetName.StartsWith("dgVoodoo2_", StringComparison.OrdinalIgnoreCase) &&
                                  assetName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) &&
                                  !assetName.Contains("_dbg", StringComparison.OrdinalIgnoreCase) &&
                                  !assetName.Contains("_dev", StringComparison.OrdinalIgnoreCase),

            _ => false
        };
    }

    private async Task ExtractTarGzAsync(string archivePath, string destPath, CancellationToken ct)
    {
        await using var fileStream = File.OpenRead(archivePath);
        await using var gzipStream = new GZipStream(fileStream, CompressionMode.Decompress);

        await using var tarReader = new TarReader(gzipStream);

        while (await tarReader.GetNextEntryAsync(copyData: true, ct) is { } entry)
        {
            if (entry.EntryType != TarEntryType.RegularFile)
                continue;

            // Strip top-level folder
            var entryName = entry.Name;
            var parts = entryName.Split('/', '\\');
            if (parts.Length <= 1)
                continue;

            var relativePath = string.Join(Path.DirectorySeparatorChar.ToString(), parts.Skip(1));
            if (string.IsNullOrEmpty(relativePath))
                continue;

            // Security: Validate path traversal
            var fullPath = Path.GetFullPath(Path.Combine(destPath, relativePath));
            var normalizedDestPath = Path.GetFullPath(destPath);
            if (!fullPath.StartsWith(normalizedDestPath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"Path traversal detected: {entry.Name}");
            }

            // Create directory if needed
            var dir = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            // Extract file
            await entry.ExtractToFileAsync(fullPath, overwrite: true, ct);
        }
    }

    private async Task ExtractZipAsync(string archivePath, string destPath, CancellationToken ct)
    {
        await Task.Run(() =>
        {
            using var archive = ZipFile.OpenRead(archivePath);

            foreach (var entry in archive.Entries)
            {
                // Skip directories
                if (string.IsNullOrEmpty(entry.Name))
                    continue;

                // Strip top-level folder
                var entryName = entry.FullName;
                var parts = entryName.Split('/', '\\');
                if (parts.Length <= 1)
                    continue;

                var relativePath = string.Join(Path.DirectorySeparatorChar.ToString(), parts.Skip(1));
                if (string.IsNullOrEmpty(relativePath))
                    continue;

                // Security: Validate path traversal
                var fullPath = Path.GetFullPath(Path.Combine(destPath, relativePath));
                var normalizedDestPath = Path.GetFullPath(destPath);
                if (!fullPath.StartsWith(normalizedDestPath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException($"Path traversal detected: {entry.FullName}");
                }

                // Create directory if needed
                var dir = Path.GetDirectoryName(fullPath);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);

                // Extract file
                entry.ExtractToFile(fullPath, overwrite: true);
            }
        }, ct);
    }

    private static void SafeDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // Ignore cleanup errors
        }
    }

    private static void SafeDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
                Directory.Delete(path, recursive: true);
        }
        catch
        {
            // Ignore cleanup errors
        }
    }

    #endregion
}
