using Moq;
using Microsoft.Extensions.Logging;
using NoVidiaApp.Core.Models;
using NoVidiaApp.Core.Services;
using NoVidiaApp.Native;

namespace NoVidiaApp.Tests.Services;

/// <summary>
/// Tests for <see cref="NvidiaProfileService2"/> focusing on profile enumeration
/// and application discovery functionality.
/// </summary>
public sealed class NvidiaProfileService2Tests
{
    /// <summary>
    /// Verifies that <see cref="NvidiaProfileService2.GetProfileDetailsAsync"/> returns
    /// a ProfileDetails object with the Applications list populated when a profile has
    /// associated applications.
    /// </summary>
    [Fact]
    public async Task GetProfileDetailsAsync_ReturnsApplications_WhenProfileHasApps()
    {
        // Arrange
        var mockExecutor = new Mock<INvApiExecutor>();
        var mockMetaService = new Mock<ISettingsMetaService>();
        var mockLogger = new Mock<ILogger<NvidiaProfileService2>>();

        // Create mock ProfileDetails with applications
        var mockProfileDetails = new ProfileDetails
        {
            Name = "TestProfile",
            IsPredefined = false,
            IsGlobal = false,
            Applications = new List<string> { "game.exe", "launcher.exe" },
            Settings = new List<SettingState>()
        };

        // Setup executor to return the mock ProfileDetails
        mockExecutor
            .Setup(x => x.EnqueueAsync(It.IsAny<Func<NvApiSession, ProfileDetails?>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(mockProfileDetails);

        var service = new NvidiaProfileService2(mockExecutor.Object, mockMetaService.Object, mockLogger.Object);

        // Act
        var result = await service.GetProfileDetailsAsync("TestProfile");

        // Assert
        Assert.NotNull(result);
        Assert.Equal("TestProfile", result.Name);
        Assert.NotEmpty(result.Applications);
        Assert.Equal(2, result.Applications.Count);
        Assert.Contains("game.exe", result.Applications);
        Assert.Contains("launcher.exe", result.Applications);
    }

    /// <summary>
    /// Verifies that <see cref="NvidiaProfileService2.GetProfileDetailsAsync"/> returns
    /// a ProfileDetails object with an empty Applications list when a profile has no
    /// associated applications.
    /// </summary>
    [Fact]
    public async Task GetProfileDetailsAsync_ReturnsEmptyApplications_WhenProfileHasNoApps()
    {
        // Arrange
        var mockExecutor = new Mock<INvApiExecutor>();
        var mockMetaService = new Mock<ISettingsMetaService>();
        var mockLogger = new Mock<ILogger<NvidiaProfileService2>>();

        // Create mock ProfileDetails with no applications
        var mockProfileDetails = new ProfileDetails
        {
            Name = "GlobalProfile",
            IsPredefined = false,
            IsGlobal = true,
            Applications = new List<string>(),
            Settings = new List<SettingState>()
        };

        // Setup executor to return the mock ProfileDetails
        mockExecutor
            .Setup(x => x.EnqueueAsync(It.IsAny<Func<NvApiSession, ProfileDetails?>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(mockProfileDetails);

        var service = new NvidiaProfileService2(mockExecutor.Object, mockMetaService.Object, mockLogger.Object);

        // Act
        var result = await service.GetProfileDetailsAsync("GlobalProfile");

        // Assert
        Assert.NotNull(result);
        Assert.Equal("GlobalProfile", result.Name);
        Assert.Empty(result.Applications);
    }

    /// <summary>
    /// Verifies that <see cref="NvidiaProfileService2.GetProfileDetailsAsync"/> returns
    /// null when the profile does not exist.
    /// </summary>
    [Fact]
    public async Task GetProfileDetailsAsync_ReturnsNull_WhenProfileNotFound()
    {
        // Arrange
        var mockExecutor = new Mock<INvApiExecutor>();
        var mockMetaService = new Mock<ISettingsMetaService>();
        var mockLogger = new Mock<ILogger<NvidiaProfileService2>>();

        // Setup executor to return null (profile not found)
        mockExecutor
            .Setup(x => x.EnqueueAsync(It.IsAny<Func<NvApiSession, ProfileDetails?>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ProfileDetails?)null);

        var service = new NvidiaProfileService2(mockExecutor.Object, mockMetaService.Object, mockLogger.Object);

        // Act
        var result = await service.GetProfileDetailsAsync("NonExistentProfile");

        // Assert
        Assert.Null(result);
    }
}
