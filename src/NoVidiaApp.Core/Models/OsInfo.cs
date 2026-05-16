namespace NoVidiaApp.Core.Models;

/// <summary>
/// Operating system information for driver lookup.
/// </summary>
public sealed record OsInfo
{
    /// <summary>NVIDIA OS ID for API queries (e.g., 57 for Win10 x64, 135 for Win11).</summary>
    public required int OsId { get; init; }

    /// <summary>Friendly OS name (e.g., "Windows 11").</summary>
    public required string Name { get; init; }

    /// <summary>Whether 64-bit.</summary>
    public required bool Is64Bit { get; init; }
}
