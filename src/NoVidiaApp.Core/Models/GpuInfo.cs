namespace NoVidiaApp.Core.Models;

/// <summary>
/// Represents detected GPU information.
/// </summary>
public sealed record GpuInfo
{
    /// <summary>GPU marketing name (e.g., "GeForce RTX 4090").</summary>
    public required string Name { get; init; }

    /// <summary>PCI Vendor ID (always "10DE" for NVIDIA).</summary>
    public required string VendorId { get; init; }

    /// <summary>PCI Device ID (e.g., "2684").</summary>
    public required string DeviceId { get; init; }

    /// <summary>NVIDIA Product Family ID for API queries.</summary>
    public int? ProductFamilyId { get; init; }

    /// <summary>Currently installed driver version (e.g., "566.14").</summary>
    public required string InstalledDriverVersion { get; init; }

    /// <summary>Whether this is a notebook/laptop GPU.</summary>
    public required bool IsNotebook { get; init; }

    /// <summary>Whether DCH (Windows Modern) drivers are installed.</summary>
    public required bool IsDchDriver { get; init; }
}
