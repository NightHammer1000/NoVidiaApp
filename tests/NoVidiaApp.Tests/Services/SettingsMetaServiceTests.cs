using NoVidiaApp.Core.Models;
using NoVidiaApp.Core.Services;

namespace NoVidiaApp.Tests.Services;

/// <summary>
/// Tests for <see cref="SettingsMetaService"/> to ensure curated settings metadata is loaded
/// and retrieved correctly from embedded resources.
/// </summary>
public sealed class SettingsMetaServiceTests
{
    /// <summary>
    /// Service instance under test for curated setting metadata.
    /// </summary>
    private readonly SettingsMetaService _service;

    /// <summary>
    /// Initializes the settings metadata service for use in tests.
    /// </summary>
    public SettingsMetaServiceTests()
    {
        _service = new SettingsMetaService();
    }

    #region AllSettings Tests

    /// <summary>
    /// Verifies that <see cref="SettingsMetaService.AllSettings"/> successfully loads settings
    /// from the embedded JSON resource.
    /// </summary>
    [Fact]
    public void AllSettings_LoadsSettings_FromEmbeddedResource()
    {
        // Act
        var settings = _service.AllSettings;

        // Assert
        Assert.NotNull(settings);
        Assert.NotEmpty(settings);
    }

    /// <summary>
    /// Verifies that <see cref="SettingsMetaService.AllSettings"/> contains specific well-known
    /// NVIDIA driver settings like Power Management and Threaded Optimization.
    /// </summary>
    [Fact]
    public void AllSettings_ContainsKnownSettings()
    {
        // Arrange - use actual setting IDs from the loaded settings
        // Power Management Mode: 0x1057EB71
        // Threaded Optimization: 0x20C1221E
        var knownIds = new uint[]
        {
            0x1057EB71, // Power Management Mode
            0x20C1221E, // Threaded Optimization
        };

        // Act
        var settings = _service.AllSettings;

        // Assert
        foreach (var knownId in knownIds)
        {
            Assert.Contains(settings, s => s.Id == knownId);
        }
    }

    /// <summary>
    /// Verifies that all settings in the curated list have valid required properties
    /// such as Name, Description, HexId, and a non-empty set of allowed values.
    /// </summary>
    [Fact]
    public void AllSettings_AllHaveRequiredProperties()
    {
        // Act
        var settings = _service.AllSettings;

        // Assert
        foreach (var setting in settings)
        {
            Assert.False(string.IsNullOrWhiteSpace(setting.Name), 
                $"Setting {setting.HexId} has no name");
            Assert.False(string.IsNullOrWhiteSpace(setting.Description), 
                $"Setting {setting.Name} has no description");
            Assert.False(string.IsNullOrWhiteSpace(setting.HexId), 
                $"Setting {setting.Name} has no hex ID");
            Assert.NotEmpty(setting.Values);
            Assert.True(Enum.IsDefined(setting.Category), 
                $"Setting {setting.Name} has invalid category");
        }
    }

    /// <summary>
    /// Verifies that every possible value for every curated setting has a display name.
    /// </summary>
    [Fact]
    public void AllSettings_ValuesHaveNames()
    {
        // Act
        var settings = _service.AllSettings;

        // Assert
        foreach (var setting in settings)
        {
            foreach (var value in setting.Values)
            {
                Assert.False(string.IsNullOrWhiteSpace(value.Name),
                    $"Setting {setting.Name} has value {value.Value} without a name");
            }
        }
    }

    #endregion

    #region GetByCategory Tests

    /// <summary>
    /// Verifies that <see cref="SettingsMetaService.GetByCategory"/> returns only settings
    /// belonging to the specified category.
    /// </summary>
    /// <param name="category">The category to filter by.</param>
    [Theory]
    [InlineData(SettingCategory.Performance)]
    [InlineData(SettingCategory.Quality)]
    [InlineData(SettingCategory.Display)]
    [InlineData(SettingCategory.Dlss)]
    public void GetByCategory_ReturnsSettingsForCategory(SettingCategory category)
    {
        // Act
        var settings = _service.GetByCategory(category);

        // Assert
        Assert.NotNull(settings);
        Assert.All(settings, s => Assert.Equal(category, s.Category));
    }

    /// <summary>
    /// Verifies that every setting in the curated list belongs to exactly one category.
    /// </summary>
    [Fact]
    public void GetByCategory_AllSettingsBelongToACategory()
    {
        // Arrange
        var allCategories = Enum.GetValues<SettingCategory>();
        var categorizedSettings = allCategories
            .SelectMany(c => _service.GetByCategory(c))
            .ToList();

        // Act & Assert
        Assert.Equal(_service.AllSettings.Count, categorizedSettings.Count);
    }

    /// <summary>
    /// Verifies that the Performance category contains the expected settings,
    /// specifically Power Management Mode.
    /// </summary>
    [Fact]
    public void GetByCategory_Performance_ContainsPowerManagement()
    {
        // Arrange - use actual ID for Power Management Mode
        const uint PowerManagementId = 0x1057EB71;

        // Act
        var performanceSettings = _service.GetByCategory(SettingCategory.Performance);

        // Assert
        Assert.Contains(performanceSettings, s => s.Id == PowerManagementId);
    }

    #endregion

    #region GetById Tests

    /// <summary>
    /// Verifies that <see cref="SettingsMetaService.GetById"/> returns the correct
    /// setting definition when provided with a valid setting ID.
    /// </summary>
    [Fact]
    public void GetById_KnownId_ReturnsSetting()
    {
        // Arrange - use actual ID for Power Management Mode
        const uint PowerManagementId = 0x1057EB71;

        // Act
        var setting = _service.GetById(PowerManagementId);

        // Assert
        Assert.NotNull(setting);
        Assert.Equal(PowerManagementId, setting.Id);
        Assert.Equal("Power Management Mode", setting.Name);
    }

    /// <summary>
    /// Verifies that <see cref="SettingsMetaService.GetById"/> returns null
    /// when provided with an ID that is not in the curated list.
    /// </summary>
    [Fact]
    public void GetById_UnknownId_ReturnsNull()
    {
        // Arrange
        const uint UnknownId = 0xDEADBEEF;

        // Act
        var setting = _service.GetById(UnknownId);

        // Assert
        Assert.Null(setting);
    }

    /// <summary>
    /// Verifies that <see cref="SettingsMetaService.GetById"/> returns the exact same
    /// object instance as found in the AllSettings collection.
    /// </summary>
    [Fact]
    public void GetById_ReturnsConsistentResults()
    {
        // Arrange
        var firstSetting = _service.AllSettings.First();

        // Act
        var retrieved = _service.GetById(firstSetting.Id);

        // Assert
        Assert.Same(firstSetting, retrieved);
    }

    #endregion

    #region IsCurated Tests

    /// <summary>
    /// Verifies that <see cref="SettingsMetaService.IsCurated"/> returns true for
    /// a setting ID that is present in the curated list.
    /// </summary>
    [Fact]
    public void IsCurated_KnownId_ReturnsTrue()
    {
        // Arrange
        var knownId = _service.AllSettings.First().Id;

        // Act
        var result = _service.IsCurated(knownId);

        // Assert
        Assert.True(result);
    }

    /// <summary>
    /// Verifies that <see cref="SettingsMetaService.IsCurated"/> returns false for
    /// a setting ID that is not present in the curated list.
    /// </summary>
    [Fact]
    public void IsCurated_UnknownId_ReturnsFalse()
    {
        // Arrange
        const uint UnknownId = 0xDEADBEEF;

        // Act
        var result = _service.IsCurated(UnknownId);

        // Assert
        Assert.False(result);
    }

    /// <summary>
    /// Verifies that <see cref="SettingsMetaService.IsCurated"/> returns true for
    /// every setting included in the AllSettings collection.
    /// </summary>
    [Fact]
    public void IsCurated_AllSettingsAreCurated()
    {
        // Act & Assert
        foreach (var setting in _service.AllSettings)
        {
            Assert.True(_service.IsCurated(setting.Id), 
                $"Setting {setting.Name} should be curated");
        }
    }

    #endregion

    #region HexId Parsing Tests

    /// <summary>
    /// Verifies that the string representation of the Hex ID in the metadata
    /// matches the numeric ID after conversion.
    /// </summary>
    [Fact]
    public void HexId_ParsedCorrectly()
    {
        // Act
        var settings = _service.AllSettings;

        // Assert
        foreach (var setting in settings)
        {
            // Parse the hexId string and compare to the Id
            var hexValue = setting.HexId.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
                ? setting.HexId[2..]
                : setting.HexId;
            var expectedId = Convert.ToUInt32(hexValue, 16);
            
            Assert.Equal(expectedId, setting.Id);
        }
    }

    #endregion
}
