using System.Text.Json.Serialization;

namespace NoVidiaApp.Core.Models;

/// <summary>
/// Defines a curated setting with metadata for display.
/// </summary>
public sealed record SettingDefinition
{
    /// <summary>
    /// The NVAPI setting ID (hex value as uint).
    /// </summary>
    public required uint Id { get; init; }

    /// <summary>
    /// The hex string representation of the ID (e.g., "0x1095DEF8").
    /// </summary>
    public required string HexId { get; init; }

    /// <summary>
    /// User-friendly display name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Plain-English description of what this setting does.
    /// </summary>
    public required string Description { get; init; }

    /// <summary>
    /// The category this setting belongs to.
    /// </summary>
    public required SettingCategory Category { get; init; }

    /// <summary>
    /// The subcategory within the category for visual grouping (e.g., "Power", "Latency", "V-Sync").
    /// </summary>
    public string? Subcategory { get; init; }

    /// <summary>
    /// Available values for this setting.
    /// </summary>
    public required IReadOnlyList<SettingValue> Values { get; init; }

    /// <summary>
    /// Whether this setting is for advanced users only.
    /// </summary>
    public bool IsAdvanced { get; init; }

    /// <summary>
    /// The driver's default value for this setting.
    /// Used when the setting is not explicitly set in a profile.
    /// </summary>
    public uint DefaultValue { get; init; }
}

/// <summary>
/// A possible value for a setting.
/// </summary>
public sealed record SettingValue
{
    /// <summary>
    /// The raw value (usually a DWORD).
    /// </summary>
    public required uint Value { get; init; }

    /// <summary>
    /// User-friendly display name for this value.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Optional description of what this value does.
    /// </summary>
    public string? Description { get; init; }
}
