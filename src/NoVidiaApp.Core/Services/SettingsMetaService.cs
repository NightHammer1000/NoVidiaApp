using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using NoVidiaApp.Core.Models;

namespace NoVidiaApp.Core.Services;

/// <summary>
/// Loads and provides metadata about curated settings from JSON.
/// </summary>
public sealed class SettingsMetaService : ISettingsMetaService
{
        /// <summary>
    /// Holds cached metadata indexes for curated settings.
    /// </summary>
    private class MetaData
    {
        /// <summary>
        /// Gets the ordered list of curated setting definitions.
        /// </summary>
        public List<SettingDefinition> List { get; } = [];

        /// <summary>
        /// Gets the settings mapped by numeric identifier.
        /// </summary>
        public Dictionary<uint, SettingDefinition> ById { get; } = [];

        /// <summary>
        /// Gets the settings grouped by category.
        /// </summary>
        public Dictionary<SettingCategory, List<SettingDefinition>> ByCategory { get; } = [];
    }

    private readonly Lazy<MetaData> _data;

    /// <summary>
    /// Gets the list of all curated setting definitions.
    /// </summary>
    public IReadOnlyList<SettingDefinition> AllSettings => _data.Value.List;

    /// <summary>
    /// Initializes a new instance of the <see cref="SettingsMetaService"/> class.
    /// </summary>
    /// <remarks>
    /// This service uses lazy loading to parse the curated settings JSON only when first accessed.
    /// </remarks>
    public SettingsMetaService()
    {
        _data = new Lazy<MetaData>(LoadMetaData);
        System.Diagnostics.Debug.WriteLine($"SettingsMetaService: Initialized (Lazy)");
    }

    /// <summary>
    /// Retrieves curated settings belonging to a specific category.
    /// </summary>
    /// <param name="category">The category to filter by.</param>
    /// <returns>A read-only list of matching setting definitions.</returns>
    public IReadOnlyList<SettingDefinition> GetByCategory(SettingCategory category)
    {
        return _data.Value.ByCategory.TryGetValue(category, out var list)
            ? list
            : [];
    }

    /// <summary>
    /// Finds a curated setting definition by its numeric identifier.
    /// </summary>
    /// <param name="settingId">The NVAPI setting ID.</param>
    /// <returns>The matching definition, or null if not found.</returns>
    public SettingDefinition? GetById(uint settingId)
    {
        return _data.Value.ById.GetValueOrDefault(settingId);
    }

    /// <summary>
    /// Determines whether a setting ID is part of the curated set.
    /// </summary>
    /// <param name="settingId">The NVAPI setting ID.</param>
    /// <returns><c>true</c> if the setting is curated; otherwise, <c>false</c>.</returns>
    public bool IsCurated(uint settingId)
    {
        return _data.Value.ById.ContainsKey(settingId);
    }

    /// <summary>
    /// Loads setting metadata from embedded resources or a development fallback path.
    /// </summary>
    /// <returns>The populated metadata container.</returns>
    private MetaData LoadMetaData()
    {
        var data = new MetaData();
        var assembly = Assembly.GetExecutingAssembly();
        var resourceName = "NoVidiaApp.Core.Data.CuratedSettings.json";

        System.Diagnostics.Debug.WriteLine($"SettingsMetaService: Loading metadata from '{resourceName}'");

        using var stream = assembly.GetManifestResourceStream(resourceName);
        if (stream is null)
        {
            System.Diagnostics.Debug.WriteLine($"SettingsMetaService: Embedded resource not found, trying file system fallback");
            // Fallback: try loading from file system (for development)
            var path = Path.Combine(AppContext.BaseDirectory, "Data", "CuratedSettings.json");
            if (File.Exists(path))
            {
                using var fileStream = File.OpenRead(path);
                ParseSettings(fileStream, data);
            }
            return data;
        }

        System.Diagnostics.Debug.WriteLine($"SettingsMetaService: Found embedded resource, parsing...");
        ParseSettings(stream, data);
        System.Diagnostics.Debug.WriteLine($"SettingsMetaService: Loaded {data.List.Count} settings");
        return data;
    }

    /// <summary>
    /// Parses the curated settings JSON stream into metadata indexes.
    /// </summary>
    /// <param name="stream">The JSON stream containing curated settings.</param>
    /// <param name="data">The metadata container to populate.</param>
    private void ParseSettings(Stream stream, MetaData data)
    {
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            Converters = { new JsonStringEnumConverter() }
        };

        try
        {
            var doc = JsonDocument.Parse(stream);
            var settingsArray = doc.RootElement.GetProperty("settings");

            foreach (var element in settingsArray.EnumerateArray())
            {
                var setting = ParseSettingDefinition(element);
                data.List.Add(setting);
                data.ById[setting.Id] = setting;

                if (!data.ByCategory.TryGetValue(setting.Category, out var categoryList))
                {
                    categoryList = [];
                    data.ByCategory[setting.Category] = categoryList;
                }
                categoryList.Add(setting);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"SettingsMetaService: Error parsing settings: {ex.Message}");
        }
    }

    /// <summary>
    /// Parses a JSON element into a strongly typed setting definition.
    /// </summary>
    /// <param name="element">The JSON element representing a single setting.</param>
    /// <returns>The parsed setting definition.</returns>
    private static SettingDefinition ParseSettingDefinition(JsonElement element)
    {
        List<SettingValue> values = [];
        foreach (var valueElement in element.GetProperty("values").EnumerateArray())
        {
            values.Add(new SettingValue
            {
                Value = valueElement.GetProperty("value").GetUInt32(),
                Name = valueElement.GetProperty("name").GetString()!,
                Description = valueElement.TryGetProperty("description", out var desc)
                    ? desc.GetString()
                    : null
            });
        }

        var categoryStr = element.GetProperty("category").GetString()!;
        var category = Enum.Parse<SettingCategory>(categoryStr, ignoreCase: true);

        // Parse ID from hexId string to ensure correct value
        // Strip "0x" prefix if present since Convert.ToUInt32 doesn't accept it
        var hexIdStr = element.GetProperty("hexId").GetString()!;
        var hexValue = hexIdStr.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            ? hexIdStr[2..]
            : hexIdStr;
        var id = Convert.ToUInt32(hexValue, 16);

        // Parse default value (fallback to first value if not specified)
        uint defaultValue = values.FirstOrDefault()?.Value ?? 0;
        if (element.TryGetProperty("defaultValue", out var defVal))
        {
            defaultValue = defVal.GetUInt32();
        }

        return new SettingDefinition
        {
            Id = id,
            HexId = hexIdStr,
            Name = element.GetProperty("name").GetString()!,
            Description = element.GetProperty("description").GetString()!,
            Category = category,
            IsAdvanced = element.TryGetProperty("isAdvanced", out var adv) && adv.GetBoolean(),
            Values = values,
            DefaultValue = defaultValue
        };
    }
}
