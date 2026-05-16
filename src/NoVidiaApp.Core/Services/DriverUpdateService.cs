using System.Diagnostics;
using System.Net.Http;
using System.Net.Http.Json;
using System.Security;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using NoVidiaApp.Core.Models;

namespace NoVidiaApp.Core.Services;

/// <summary>
/// Service for checking, downloading, and installing NVIDIA driver updates.
/// </summary>
/// <remarks>
/// This service interfaces with NVIDIA's official AjaxDriverService API to find
/// compatible driver updates based on GPU and OS identification.
/// It also handles secure downloading and digital signature verification of installers.
/// </remarks>
public sealed partial class DriverUpdateService : IDriverUpdateService
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<DriverUpdateService> _logger;
    private const string ApiEndpoint =
        "https://gfwsl.geforce.com/services_toolkit/services/com/nvidia/services/AjaxDriverService.php";

    /// <summary>
    /// Initializes a new instance of the <see cref="DriverUpdateService"/> class.
    /// </summary>
    /// <param name="httpClientFactory">Factory for creating HTTP clients.</param>
    /// <param name="logger">Logger for event and error tracking.</param>
    public DriverUpdateService(IHttpClientFactory httpClientFactory, ILogger<DriverUpdateService> logger)
    {
        _httpClient = httpClientFactory.CreateClient("DriverUpdate");
        _logger = logger;
    }

    /// <inheritdoc />
    /// <summary>
    /// Checks for the latest compatible NVIDIA driver update.
    /// </summary>
    /// <param name="gpu">The target GPU information.</param>
    /// <param name="os">The current operating system information.</param>
    /// <param name="preferStudioDriver">Whether to check for Studio drivers instead of Game Ready drivers.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Update information if a compatible driver is found; otherwise, null.</returns>
    public async Task<DriverUpdateInfo?> CheckForUpdateAsync(
        GpuInfo gpu,
        OsInfo os,
        bool preferStudioDriver = false,
        CancellationToken ct = default)
    {
        if (gpu.ProductFamilyId is null)
            return null;

        // Build API URL
        // upCRD: 0 = Game Ready Driver, 1 = Studio Driver
        var url = $"{ApiEndpoint}?func=DriverManualLookup" +
                  $"&pfid={gpu.ProductFamilyId}" +
                  $"&osID={os.OsId}" +
                  $"&dch={(gpu.IsDchDriver ? 1 : 0)}" +
                  $"&upCRD={(preferStudioDriver ? 1 : 0)}";

        try
        {
            var response = await _httpClient.GetStringAsync(url, ct);
            using var doc = JsonDocument.Parse(response);
            var root = doc.RootElement;

            // Check success - API may return "1" (string) or 1 (number)
            if (!root.TryGetProperty("Success", out var successProp) ||
                !IsSuccessValue(successProp))
            {
                // If non-DCH failed and we haven't tried DCH, try DCH
                if (!gpu.IsDchDriver && Environment.OSVersion.Version.Build >= 10240)
                {
                    var dchGpu = gpu with { IsDchDriver = true };
                    return await CheckForUpdateAsync(dchGpu, os, preferStudioDriver, ct);
                }
                return null;
            }

            // Parse response
            if (!root.TryGetProperty("IDS", out var idsArray) ||
                idsArray.GetArrayLength() == 0)
                return null;

            var downloadInfo = idsArray[0].GetProperty("downloadInfo");

            var downloadUrl = downloadInfo.GetProperty("DownloadURL").GetString()!;

            // Fix HTTP to HTTPS and use international mirror
            downloadUrl = NormalizeDownloadUrl(downloadUrl);

            var version = downloadInfo.GetProperty("Version").GetString()!;

            DateTimeOffset releaseDate = DateTimeOffset.MinValue;
            if (downloadInfo.TryGetProperty("ReleaseDateTime", out var releaseDateProp))
            {
                DateTimeOffset.TryParse(releaseDateProp.GetString(), out releaseDate);
            }

            // Get file size via HEAD request
            long fileSize = 0;
            try
            {
                using var headRequest = new HttpRequestMessage(HttpMethod.Head, downloadUrl);
                using var headResponse = await _httpClient.SendAsync(headRequest, ct);
                if (headResponse.IsSuccessStatusCode)
                {
                    fileSize = headResponse.Content.Headers.ContentLength ?? 0;
                }
            }
            catch
            {
                // File size is nice to have but not critical
            }

            // Parse release notes
            string? releaseNotes = null;
            if (downloadInfo.TryGetProperty("ReleaseNotes", out var notesProp))
            {
                releaseNotes = Uri.UnescapeDataString(notesProp.GetString() ?? "");
            }

            // Determine if update/switch is available
            // Show as "available" when versions DIFFER (not just newer)
            // This handles GRD <-> Studio switches where version might be "lower"
            // Since we cannot detect installed driver type (GRD vs Studio),
            // any version difference means user should be offered the driver
            var installedParsed = ParseVersionNumber(gpu.InstalledDriverVersion);
            var remoteParsed = ParseVersionNumber(version);
            var versionsAreDifferent = remoteParsed != installedParsed;

            return new DriverUpdateInfo
            {
                Version = version,
                DownloadUrl = downloadUrl,
                FileSizeBytes = fileSize,
                ReleaseDate = releaseDate,
                ReleaseNotes = releaseNotes,
                DriverType = preferStudioDriver ? "Studio Driver" : "Game Ready Driver",
                Platform = gpu.IsNotebook ? "Notebook" : "Desktop",
                IsUpdateAvailable = versionsAreDifferent,
                InstalledVersion = gpu.InstalledDriverVersion
            };
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "HTTP error during update check");
            return null;
        }
        catch (JsonException ex)
        {
            _logger.LogError(ex, "JSON parsing error during update check");
            return null;
        }
    }

    /// <inheritdoc />
    /// <summary>
    /// Downloads a driver installer file with progress reporting.
    /// </summary>
    /// <param name="updateInfo">Information about the driver update to download.</param>
    /// <param name="destinationFolder">Directory where the installer should be saved.</param>
    /// <param name="progress">Optional progress reporter.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The full path to the downloaded installer file.</returns>
    public async Task<string> DownloadDriverAsync(
        DriverUpdateInfo updateInfo,
        string destinationFolder,
        IProgress<DownloadProgress>? progress = null,
        CancellationToken ct = default)
    {
        Directory.CreateDirectory(destinationFolder);

        // SEC-005: Sanitize filename
        var rawFileName = Path.GetFileName(new Uri(updateInfo.DownloadUrl).LocalPath);
        var fileName = SanitizeFileName(rawFileName);

        var filePath = Path.Combine(destinationFolder, fileName);
        var tempPath = filePath + ".part";

        // Delete existing partial download
        if (File.Exists(tempPath))
            File.Delete(tempPath);

        // Check if already downloaded
        if (File.Exists(filePath))
        {
            var existingSize = new FileInfo(filePath).Length;
            if (existingSize == updateInfo.FileSizeBytes || updateInfo.FileSizeBytes == 0)
            {
                progress?.Report(new DownloadProgress
                {
                    BytesDownloaded = existingSize,
                    TotalBytes = existingSize,
                    State = DownloadState.Completed
                });
                return filePath;
            }
            // File size mismatch - re-download
            File.Delete(filePath);
        }

        try
        {
            using var response = await _httpClient.GetAsync(
                updateInfo.DownloadUrl,
                HttpCompletionOption.ResponseHeadersRead,
                ct);

            response.EnsureSuccessStatusCode();

            var totalBytes = response.Content.Headers.ContentLength ?? updateInfo.FileSizeBytes;
            var bytesRead = 0L;

            await using var contentStream = await response.Content.ReadAsStreamAsync(ct);
            await using var fileStream = new FileStream(
                tempPath, FileMode.Create, FileAccess.Write, FileShare.None,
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

            // Close stream before moving
            await fileStream.FlushAsync(ct);
            fileStream.Close();

            // Rename temp to final
            File.Move(tempPath, filePath, overwrite: true);

            progress?.Report(new DownloadProgress
            {
                BytesDownloaded = bytesRead,
                TotalBytes = totalBytes,
                State = DownloadState.Completed
            });

            return filePath;
        }
        catch (OperationCanceledException)
        {
            progress?.Report(new DownloadProgress
            {
                BytesDownloaded = 0,
                TotalBytes = updateInfo.FileSizeBytes,
                State = DownloadState.Cancelled
            });

            // Cleanup partial file
            SafeDeleteFile(tempPath);
            throw;
        }
        catch (Exception ex)
        {
            progress?.Report(new DownloadProgress
            {
                BytesDownloaded = 0,
                TotalBytes = updateInfo.FileSizeBytes,
                State = DownloadState.Failed,
                ErrorMessage = ex.Message
            });

            // Cleanup partial file
            SafeDeleteFile(tempPath);
            throw;
        }
    }

    /// <inheritdoc />
    /// <summary>
    /// Launches the driver installer process and waits for it to exit.
    /// </summary>
    /// <param name="installerPath">Path to the driver installer executable.</param>
    /// <param name="silent">Whether to perform a silent installation.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the installer process exits.</returns>
    public async Task InstallDriverAsync(string installerPath, bool silent = false, CancellationToken ct = default)
    {
        if (!File.Exists(installerPath))
            throw new FileNotFoundException("Driver installer not found", installerPath);

        // SEC-001: Verify signature
        if (!VerifySignature(installerPath))
        {
            _logger.LogWarning("Digital signature verification failed for {Type} at {Path}", "Installer", installerPath);
            throw new SecurityException("The driver installer invalid digital signature or is not signed by NVIDIA.");
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = installerPath,
            UseShellExecute = true, // Must be true for UAC elevation
            Arguments = silent ? "/s /noreboot" : ""
        };

        try
        {
            using var process = Process.Start(startInfo);
            if (process != null)
            {
                await process.WaitForExitAsync(ct);
            }
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Installation cancelled by user");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to launch installer");
            throw;
        }
    }

    /// <summary>
    /// Verifies that the installer file is digitally signed by NVIDIA.
    /// </summary>
    /// <param name="filePath">Path to the installer file.</param>
    /// <returns><c>true</c> when the signature chain is valid and the subject is NVIDIA; otherwise <c>false</c>.</returns>
    private bool VerifySignature(string filePath)
    {
        try
        {
            using var cert = X509CertificateLoader.LoadCertificateFromFile(filePath);
            // Verify chain
            using var chain = new X509Chain();
            chain.ChainPolicy.RevocationMode = X509RevocationMode.Online;
            chain.ChainPolicy.UrlRetrievalTimeout = TimeSpan.FromSeconds(10);

            // Allow unknown revocation if offline, but prefer online check
            chain.ChainPolicy.RevocationFlag = X509RevocationFlag.ExcludeRoot;

            if (!chain.Build(cert))
            {
                _logger.LogWarning("Certificate chain validation failed for {Path}", filePath);
                return false;
            }

            // Check Subject for NVIDIA
            var isNvidia = cert.SubjectName.Name.Contains("NVIDIA Corporation", StringComparison.OrdinalIgnoreCase) ||
                           cert.SubjectName.Name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase);

            if (!isNvidia)
            {
                _logger.LogWarning("Certificate subject mismatch: {Subject}", cert.SubjectName.Name);
            }

            return isNvidia;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to verify signature for {Path}", filePath);
            return false;
        }
    }

    /// <summary>
    /// Removes unsafe characters from a downloaded filename.
    /// </summary>
    /// <param name="fileName">Raw filename from the download URL.</param>
    /// <returns>Sanitized filename safe for use on disk.</returns>
    private static string SanitizeFileName(string fileName)
    {
        // Allow alphanumeric, dot, underscore, dash
        // Remove anything else
        var clean = FileNameRegex().Replace(fileName, "");
        if (string.IsNullOrWhiteSpace(clean))
            return "nvidia-driver-setup.exe";
        return clean;
    }

    [GeneratedRegex(@"[^a-zA-Z0-9\._\-]", RegexOptions.IgnoreCase)]
    private static partial Regex FileNameRegex();

    /// <summary>
    /// Normalizes NVIDIA download URLs for HTTPS and mirror consistency.
    /// </summary>
    /// <param name="url">Raw URL returned by the NVIDIA API.</param>
    /// <returns>Normalized HTTPS URL using the international mirror.</returns>
    private static string NormalizeDownloadUrl(string url)
    {
        // Ensure HTTPS
        if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
            url = "https://" + url[7..];
        else if (!url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            url = "https://" + url;

        // Use international mirror for better availability
        url = url.Replace("us.download.nvidia.com", "international.download.nvidia.com");

        return url;
    }

    /// <summary>
    /// Converts a dotted driver version string into a numeric comparison value.
    /// </summary>
    /// <param name="version">Driver version in dotted format (e.g. 566.14).</param>
    /// <returns>Integer representation for comparisons, or 0 on failure.</returns>
    private static int ParseVersionNumber(string version)
    {
        // "566.14" -> 56614
        return int.TryParse(version.Replace(".", ""), out var n) ? n : 0;
    }

    /// <summary>
    /// Determines whether the API success field indicates a successful response.
    /// </summary>
    /// <param name="element">JSON element containing the Success value.</param>
    /// <returns><c>true</c> when the value is numeric or string 1; otherwise <c>false</c>.</returns>
    private static bool IsSuccessValue(JsonElement element)
    {
        // NVIDIA API may return Success as number (1) or string ("1")
        if (element.ValueKind == JsonValueKind.Number)
        {
            return element.GetInt32() == 1;
        }
        if (element.ValueKind == JsonValueKind.String)
        {
            return element.GetString() == "1";
        }
        return false;
    }

    /// <summary>
    /// Attempts to delete a file while suppressing cleanup errors.
    /// </summary>
    /// <param name="path">File path to delete.</param>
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
}
