using NoVidiaApp.Core.Models;

namespace NoVidiaApp.Core.Services;

/// <summary>
/// Service for accessing metadata and definitions of curated NVIDIA driver settings.
/// </summary>
/// <remarks>
/// This service provides information about the curated settings that NoVidiaApp 
/// exposes, including their names, descriptions, and possible values.
/// </remarks>
public interface ISettingsMetaService
{
    /// <summary>
    /// Gets a collection of all curated driver setting definitions.
    /// </summary>
    IReadOnlyList<SettingDefinition> AllSettings { get; }

    /// <summary>
    /// Retrieves a filtered list of setting definitions belonging to a specific category.
    /// </summary>
    /// <param name="category">The category to filter by (e.g., Performance, Quality, DLSS).</param>
    /// <returns>A read-only list of <see cref="SettingDefinition"/> objects in the specified category.</returns>
    IReadOnlyList<SettingDefinition> GetByCategory(SettingCategory category);

    /// <summary>
    /// Retrieves the definition for a specific setting by its NVAPI identifier.
    /// </summary>
    /// <param name="settingId">The NVAPI-specific ID of the setting.</param>
    /// <returns>The <see cref="SettingDefinition"/> if found; otherwise, <see langword="null"/>.</returns>
    SettingDefinition? GetById(uint settingId);

    /// <summary>
    /// Determines whether a specific setting ID is included in the application's curated list.
    /// </summary>
    /// <param name="settingId">The NVAPI-specific ID of the setting.</param>
    /// <returns><see langword="true"/> if the setting is curated; otherwise, <see langword="false"/>.</returns>
    bool IsCurated(uint settingId);
}
