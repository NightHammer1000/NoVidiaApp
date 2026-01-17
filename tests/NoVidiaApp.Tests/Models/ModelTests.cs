using NoVidiaApp.Core.Models;

namespace NoVidiaApp.Tests.Models;

/// <summary>
/// Tests for model records to verify record semantics and equality.
/// </summary>
public sealed class ModelTests
{
    #region GpuInfo Tests

    [Fact]
    public void GpuInfo_RecordEquality_WorksCorrectly()
    {
        // Arrange
        var gpu1 = new GpuInfo
        {
            Name = "GeForce RTX 4090",
            VendorId = "10DE",
            DeviceId = "2684",
            ProductFamilyId = 949,
            InstalledDriverVersion = "566.14",
            IsNotebook = false,
            IsDchDriver = true
        };

        var gpu2 = new GpuInfo
        {
            Name = "GeForce RTX 4090",
            VendorId = "10DE",
            DeviceId = "2684",
            ProductFamilyId = 949,
            InstalledDriverVersion = "566.14",
            IsNotebook = false,
            IsDchDriver = true
        };

        // Act & Assert
        Assert.Equal(gpu1, gpu2);
        Assert.True(gpu1 == gpu2);
    }

    [Fact]
    public void GpuInfo_RecordInequality_WorksCorrectly()
    {
        // Arrange
        var gpu1 = new GpuInfo
        {
            Name = "GeForce RTX 4090",
            VendorId = "10DE",
            DeviceId = "2684",
            InstalledDriverVersion = "566.14",
            IsNotebook = false,
            IsDchDriver = true
        };

        var gpu2 = new GpuInfo
        {
            Name = "GeForce RTX 4080", // Different
            VendorId = "10DE",
            DeviceId = "2684",
            InstalledDriverVersion = "566.14",
            IsNotebook = false,
            IsDchDriver = true
        };

        // Act & Assert
        Assert.NotEqual(gpu1, gpu2);
        Assert.True(gpu1 != gpu2);
    }

    [Fact]
    public void GpuInfo_WithExpression_CreatesModifiedCopy()
    {
        // Arrange
        var original = new GpuInfo
        {
            Name = "GeForce RTX 4090",
            VendorId = "10DE",
            DeviceId = "2684",
            InstalledDriverVersion = "560.00",
            IsNotebook = false,
            IsDchDriver = true
        };

        // Act
        var modified = original with { InstalledDriverVersion = "566.14" };

        // Assert
        Assert.NotEqual(original, modified);
        Assert.Equal("560.00", original.InstalledDriverVersion);
        Assert.Equal("566.14", modified.InstalledDriverVersion);
        Assert.Equal(original.Name, modified.Name);
    }

    #endregion

    #region ProfileSummary Tests

    [Fact]
    public void ProfileSummary_RecordEquality_WorksCorrectly()
    {
        // Arrange
        var profile1 = new ProfileSummary
        {
            Name = "Cyberpunk 2077",
            IsPredefined = true,
            IsGlobal = false
        };

        var profile2 = new ProfileSummary
        {
            Name = "Cyberpunk 2077",
            IsPredefined = true,
            IsGlobal = false
        };

        // Act & Assert
        Assert.Equal(profile1, profile2);
    }

    [Fact]
    public void ProfileSummary_GlobalProfile_HasCorrectProperties()
    {
        // Arrange
        var globalProfile = new ProfileSummary
        {
            Name = "Base Profile",
            IsPredefined = true,
            IsGlobal = true
        };

        // Assert
        Assert.True(globalProfile.IsGlobal);
        Assert.True(globalProfile.IsPredefined);
        Assert.Equal("Base Profile", globalProfile.Name);
    }

    #endregion

    #region ProfileDetails Tests

    [Fact]
    public void ProfileDetails_CanContainEmptyCollections()
    {
        // Arrange
        var profile = new ProfileDetails
        {
            Name = "Test Profile",
            IsPredefined = false,
            IsGlobal = false,
            Applications = [],
            Settings = []
        };

        // Assert
        Assert.Empty(profile.Applications);
        Assert.Empty(profile.Settings);
    }

    [Fact]
    public void ProfileDetails_RecordEquality_ComparesCollections()
    {
        // Arrange
        var profile1 = new ProfileDetails
        {
            Name = "Test",
            IsPredefined = false,
            IsGlobal = false,
            Applications = ["game.exe"],
            Settings = []
        };

        var profile2 = new ProfileDetails
        {
            Name = "Test",
            IsPredefined = false,
            IsGlobal = false,
            Applications = ["game.exe"],
            Settings = []
        };

        // Note: Record equality for IReadOnlyList compares references, not contents
        // So these won't be equal unless we use the same list instance
        Assert.NotEqual(profile1, profile2); // Different list instances
    }

    #endregion

    #region DetectedGame Tests

    [Fact]
    public void DetectedGame_RecordEquality_WorksCorrectly()
    {
        // Arrange
        var game1 = new DetectedGame
        {
            Name = "Cyberpunk 2077",
            InstallPath = @"C:\Games\Cyberpunk 2077",
            Platform = "Steam",
            ExecutablePath = @"C:\Games\Cyberpunk 2077\bin\x64\Cyberpunk2077.exe",
            PlatformId = "1091500"
        };

        var game2 = new DetectedGame
        {
            Name = "Cyberpunk 2077",
            InstallPath = @"C:\Games\Cyberpunk 2077",
            Platform = "Steam",
            ExecutablePath = @"C:\Games\Cyberpunk 2077\bin\x64\Cyberpunk2077.exe",
            PlatformId = "1091500"
        };

        // Act & Assert
        Assert.Equal(game1, game2);
    }

    [Fact]
    public void DetectedGame_OptionalPropertiesCanBeNull()
    {
        // Arrange
        var game = new DetectedGame
        {
            Name = "Unknown Game",
            InstallPath = @"C:\Games\Unknown",
            Platform = "Manual",
            ExecutablePath = null,
            PlatformId = null
        };

        // Assert
        Assert.Null(game.ExecutablePath);
        Assert.Null(game.PlatformId);
    }

    #endregion

    #region SettingDefinition Tests

    [Fact]
    public void SettingDefinition_RecordEquality_WorksCorrectly()
    {
        // Arrange
        var values = new List<SettingValue>
        {
            new() { Value = 0, Name = "Off" },
            new() { Value = 1, Name = "On" }
        };

        var setting1 = new SettingDefinition
        {
            Id = 0x12345678,
            HexId = "0x12345678",
            Name = "Test Setting",
            Description = "A test setting",
            Category = SettingCategory.Performance,
            Values = values,
            DefaultValue = 0
        };

        var setting2 = new SettingDefinition
        {
            Id = 0x12345678,
            HexId = "0x12345678",
            Name = "Test Setting",
            Description = "A test setting",
            Category = SettingCategory.Performance,
            Values = values, // Same list reference
            DefaultValue = 0
        };

        // Act & Assert
        Assert.Equal(setting1, setting2);
    }

    [Fact]
    public void SettingValue_RecordEquality_WorksCorrectly()
    {
        // Arrange
        var value1 = new SettingValue
        {
            Value = 1,
            Name = "Enabled",
            Description = "Enable the feature"
        };

        var value2 = new SettingValue
        {
            Value = 1,
            Name = "Enabled",
            Description = "Enable the feature"
        };

        // Act & Assert
        Assert.Equal(value1, value2);
    }

    [Fact]
    public void SettingValue_OptionalDescriptionCanBeNull()
    {
        // Arrange
        var value = new SettingValue
        {
            Value = 0,
            Name = "Default",
            Description = null
        };

        // Assert
        Assert.Null(value.Description);
    }

    #endregion

    #region SettingCategory Tests

    [Fact]
    public void SettingCategory_HasExpectedValues()
    {
        // Assert
        Assert.True(Enum.IsDefined(typeof(SettingCategory), SettingCategory.Performance));
        Assert.True(Enum.IsDefined(typeof(SettingCategory), SettingCategory.Quality));
        Assert.True(Enum.IsDefined(typeof(SettingCategory), SettingCategory.Display));
        Assert.True(Enum.IsDefined(typeof(SettingCategory), SettingCategory.Dlss));
        Assert.True(Enum.IsDefined(typeof(SettingCategory), SettingCategory.Vr));
    }

    [Fact]
    public void SettingCategory_AllValuesAreDefined()
    {
        // Arrange
        var allValues = Enum.GetValues<SettingCategory>();

        // Assert
        Assert.Equal(5, allValues.Length);
    }

    #endregion

    #region OsInfo Tests

    [Fact]
    public void OsInfo_RecordEquality_WorksCorrectly()
    {
        // Arrange
        var os1 = new OsInfo
        {
            OsId = 135,
            Name = "Windows 11",
            Is64Bit = true
        };

        var os2 = new OsInfo
        {
            OsId = 135,
            Name = "Windows 11",
            Is64Bit = true
        };

        // Act & Assert
        Assert.Equal(os1, os2);
    }

    #endregion

    #region DownloadProgress Tests

    [Fact]
    public void DownloadProgress_CalculatesProgressPercentage()
    {
        // Arrange
        var progress = new DownloadProgress
        {
            BytesDownloaded = 500_000_000, // 500 MB
            TotalBytes = 1_000_000_000, // 1 GB
            State = DownloadState.Downloading
        };

        // Act
        var percentage = (double)progress.BytesDownloaded / progress.TotalBytes * 100;

        // Assert
        Assert.Equal(50.0, percentage);
    }

    [Fact]
    public void DownloadState_HasExpectedValues()
    {
        // Assert
        Assert.True(Enum.IsDefined(typeof(DownloadState), DownloadState.NotStarted));
        Assert.True(Enum.IsDefined(typeof(DownloadState), DownloadState.Downloading));
        Assert.True(Enum.IsDefined(typeof(DownloadState), DownloadState.Completed));
        Assert.True(Enum.IsDefined(typeof(DownloadState), DownloadState.Cancelled));
        Assert.True(Enum.IsDefined(typeof(DownloadState), DownloadState.Failed));
    }

    [Fact]
    public void DownloadProgress_PercentComplete_CalculatesCorrectly()
    {
        // Arrange
        var progress = new DownloadProgress
        {
            BytesDownloaded = 500_000_000,
            TotalBytes = 1_000_000_000,
            State = DownloadState.Downloading
        };

        // Assert
        Assert.Equal(50.0, progress.PercentComplete);
    }

    [Fact]
    public void DownloadProgress_PercentComplete_HandlesZeroTotal()
    {
        // Arrange
        var progress = new DownloadProgress
        {
            BytesDownloaded = 0,
            TotalBytes = 0,
            State = DownloadState.NotStarted
        };

        // Assert
        Assert.Equal(0.0, progress.PercentComplete);
    }

    [Fact]
    public void DownloadProgress_FormatsBytes_Correctly()
    {
        // Arrange
        var progress = new DownloadProgress
        {
            BytesDownloaded = 500_000_000, // ~476 MB
            TotalBytes = 1_000_000_000, // ~953 MB
            State = DownloadState.Downloading
        };

        // Assert
        Assert.Contains("MB", progress.BytesDownloadedFormatted);
        Assert.Contains("MB", progress.TotalBytesFormatted);
    }

    [Fact]
    public void DownloadProgress_FormatsLargeBytes_AsGB()
    {
        // Arrange
        var progress = new DownloadProgress
        {
            BytesDownloaded = 2_000_000_000L, // ~1.86 GB
            TotalBytes = 2_000_000_000L,
            State = DownloadState.Completed
        };

        // Assert
        Assert.Contains("GB", progress.BytesDownloadedFormatted);
    }

    #endregion
}
