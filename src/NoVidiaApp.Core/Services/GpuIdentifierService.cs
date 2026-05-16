using System.Management;
using System.Runtime.Versioning;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using NoVidiaApp.Core.Models;

namespace NoVidiaApp.Core.Services;

/// <summary>
/// Service for detecting GPU and OS information using WMI and registry.
/// </summary>
/// <remarks>
/// This service provides detailed hardware identification, including product family mapping
/// to match physical GPUs with NVIDIA driver requirements. It uses WMI queries for 
/// hardware enumeration and registry checks for driver type detection (DCH vs Standard).
/// </remarks>
[SupportedOSPlatform("windows")]
public sealed partial class GpuIdentifierService : IGpuIdentifierService
{
    private readonly Lazy<Dictionary<string, int>> _desktopMapping;
    private readonly Lazy<Dictionary<string, int>> _notebookMapping;

    // Regex to extract GPU model name from WMI full name
    // Matches: "NVIDIA GeForce RTX 4090" -> "GeForce RTX 4090"
    [GeneratedRegex(@"(?<=NVIDIA )(.*(?= \([A-Z]+\))|.*(?= [0-9]+GB)|.*(?= with Max-Q Design)|.*(?= COLLECTORS EDITION)|.*)")]
    private static partial Regex GpuNameRegex();

    /// <summary>
    /// Initializes a new instance of the <see cref="GpuIdentifierService"/> class.
    /// </summary>
    public GpuIdentifierService()
    {
        _desktopMapping = new Lazy<Dictionary<string, int>>(() => LoadMappingCategory("desktop"));
        _notebookMapping = new Lazy<Dictionary<string, int>>(() => LoadMappingCategory("notebook"));
    }

    /// <inheritdoc />
    /// <summary>
    /// Scans the system for all installed NVIDIA GPUs asynchronously.
    /// </summary>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A collection of detected GPU information.</returns>
    public async Task<IReadOnlyList<GpuInfo>> DetectGpusAsync(CancellationToken ct = default)
    {
        return await Task.Run(DetectGpusInternal, ct);
    }

    /// <inheritdoc />
    /// <summary>
    /// Retrieves current Windows operating system details.
    /// </summary>
    /// <returns>An <see cref="OsInfo"/> record containing version and architecture details.</returns>
    public OsInfo GetOsInfo()
    {
        var version = Environment.OSVersion.Version;
        var is64Bit = Environment.Is64BitOperatingSystem;

        // Windows 11 detection (build >= 22000)
        bool isWin11 = version is { Major: 10, Minor: 0 } && version.Build >= 22000;

        // NVIDIA OS IDs: 135 = Win11, 57 = Win10 64-bit, 56 = Win10 32-bit
        int osId = isWin11 ? 135 : (is64Bit ? 57 : 56);
        string name = isWin11 ? "Windows 11" : $"Windows 10 {(is64Bit ? "64-bit" : "32-bit")}";

        return new OsInfo
        {
            OsId = osId,
            Name = name,
            Is64Bit = is64Bit
        };
    }

    /// <inheritdoc />
    /// <summary>
    /// Maps a GPU model name to its corresponding NVIDIA product family ID.
    /// </summary>
    /// <param name="gpuName">The cleaned GPU model name.</param>
    /// <param name="isNotebook">Whether the target system is a notebook.</param>
    /// <returns>The product family ID if found; otherwise, null.</returns>
    public int? GetProductFamilyId(string gpuName, bool isNotebook)
    {
        var mapping = isNotebook ? _notebookMapping.Value : _desktopMapping.Value;

        // Try exact match first
        if (mapping.TryGetValue(gpuName, out var id))
            return id;

        // Try other category (e.g., eGPU desktop card in notebook)
        var otherMapping = isNotebook ? _desktopMapping.Value : _notebookMapping.Value;
        if (otherMapping.TryGetValue(gpuName, out id))
            return id;

        // Try case-insensitive search
        var normalizedName = gpuName.ToUpperInvariant();
        foreach (var kvp in mapping)
        {
            if (kvp.Key.ToUpperInvariant() == normalizedName)
                return kvp.Value;
        }

        return null;
    }

    /// <summary>
    /// Performs the WMI query and mapping lookup to build GPU details.
    /// </summary>
    /// <returns>List of detected NVIDIA GPU records.</returns>
    private List<GpuInfo> DetectGpusInternal()
    {
        var gpus = new List<GpuInfo>();
        bool isNotebook = DetectIsNotebook();
        bool isDch = DetectIsDchDriver();

        using var searcher = new ManagementObjectSearcher(
            "SELECT Name, DriverVersion, PNPDeviceID FROM Win32_VideoController");

        foreach (ManagementObject gpu in searcher.Get())
        {
            var pnpId = gpu["PNPDeviceID"]?.ToString() ?? "";
            if (!pnpId.Contains("&DEV_")) continue;

            var parts = pnpId.Split("&DEV_");
            if (parts.Length < 2) continue;

            var vendorId = parts[0].Length >= 4 ? parts[0][^4..] : "";
            var deviceId = parts[1].Length >= 4 ? parts[1][..4] : "";

            // Only NVIDIA GPUs (vendor ID 10DE)
            if (!vendorId.Equals("10DE", StringComparison.OrdinalIgnoreCase))
                continue;

            var rawName = gpu["Name"]?.ToString() ?? "Unknown";
            var rawVersion = gpu["DriverVersion"]?.ToString() ?? "";

            // Clean GPU name and version
            var gpuName = CleanGpuName(rawName);
            var version = CleanDriverVersion(rawVersion);
            var pfid = GetProductFamilyId(gpuName, isNotebook);

            gpus.Add(new GpuInfo
            {
                Name = gpuName,
                VendorId = vendorId,
                DeviceId = deviceId,
                ProductFamilyId = pfid,
                InstalledDriverVersion = version,
                IsNotebook = isNotebook,
                IsDchDriver = isDch
            });
        }

        return gpus;
    }

    /// <summary>
    /// Detects whether the current system is a notebook chassis using WMI.
    /// </summary>
    /// <returns><c>true</c> when the chassis type indicates a notebook; otherwise <c>false</c>.</returns>
    private static bool DetectIsNotebook()
    {
        // Chassis types that indicate notebook/laptop
        int[] notebookTypes = [1, 8, 9, 10, 11, 12, 14, 18, 21, 31, 32];

        try
        {
            using var searcher = new ManagementClass("Win32_SystemEnclosure");
            foreach (ManagementObject obj in searcher.GetInstances())
            {
                if (obj["ChassisTypes"] is ushort[] types)
                {
                    foreach (var type in types)
                    {
                        if (notebookTypes.Contains(type))
                            return true;
                    }
                }
            }
        }
        catch
        {
            // If WMI fails, assume desktop
        }

        return false;
    }

    /// <summary>
    /// Detects whether the installed NVIDIA driver uses the DCH packaging model.
    /// </summary>
    /// <returns><c>true</c> when the DCH registry marker is present; otherwise <c>false</c>.</returns>
    private static bool DetectIsDchDriver()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(
                @"SYSTEM\CurrentControlSet\Services\nvlddmkm", false);
            return key?.GetValue("DCHUVen") != null;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Normalizes a WMI GPU name into the product-friendly model name.
    /// </summary>
    /// <param name="rawName">Raw GPU name from WMI.</param>
    /// <returns>Normalized GPU model name.</returns>
    private static string CleanGpuName(string rawName)
    {
        var match = GpuNameRegex().Match(rawName);
        if (match.Success)
        {
            return match.Value.Trim()
                .Replace("Super", "SUPER"); // Normalize naming
        }

        // Fallback: remove "NVIDIA " prefix
        return rawName.Replace("NVIDIA ", "", StringComparison.OrdinalIgnoreCase).Trim();
    }

    /// <summary>
    /// Converts WMI driver version format into NVIDIA display version format.
    /// </summary>
    /// <param name="rawVersion">Raw WMI driver version string.</param>
    /// <returns>Driver version in NVIDIA display format.</returns>
    private static string CleanDriverVersion(string rawVersion)
    {
        // WMI returns version like "31.0.15.6614" - we want "566.14"
        var clean = rawVersion.Replace(".", "");
        if (clean.Length >= 5)
        {
            var last5 = clean[^5..];
            return $"{last5[..3]}.{last5[3..]}";
        }
        return rawVersion;
    }

    /// <summary>
    /// Loads a GPU mapping dictionary from embedded resources or fallback file.
    /// </summary>
    /// <param name="category">Mapping category name (desktop or notebook).</param>
    /// <returns>Dictionary mapping GPU names to product family IDs.</returns>
    private static Dictionary<string, int> LoadMappingCategory(string category)
    {
        var assembly = typeof(GpuIdentifierService).Assembly;
        var resourceName = "NoVidiaApp.Core.Data.GpuMapping.json";

        using var stream = assembly.GetManifestResourceStream(resourceName);
        if (stream == null)
        {
            // Fallback: try to load from file (development)
            var fallbackPath = Path.Combine(AppContext.BaseDirectory, "Data", "GpuMapping.json");
            if (File.Exists(fallbackPath))
            {
                using var fileStream = File.OpenRead(fallbackPath);
                return ParseMappingCategory(fileStream, category);
            }
            return new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        }

        return ParseMappingCategory(stream, category);
    }

    /// <summary>
    /// Parses a mapping category from a GPU mapping JSON stream.
    /// </summary>
    /// <param name="stream">Stream containing the GPU mapping JSON.</param>
    /// <param name="category">Mapping category name (desktop or notebook).</param>
    /// <returns>Dictionary mapping GPU names to product family IDs.</returns>
    private static Dictionary<string, int> ParseMappingCategory(Stream stream, string category)
    {
        using var doc = JsonDocument.Parse(stream);
        var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        if (doc.RootElement.TryGetProperty(category, out var categoryElement))
        {
            foreach (var prop in categoryElement.EnumerateObject())
            {
                if (int.TryParse(prop.Value.GetString(), out var id))
                    result[prop.Name] = id;
            }
        }

        return result;
    }
}
