using Moq;
using NoVidiaApp.Core.Services;
using NoVidiaApp.ViewModels;
using System.Threading.Tasks;
using Xunit;

namespace NoVidiaApp.Tests.ViewModels;

/// <summary>
/// Tests for <see cref="SettingsViewModel"/> behavior, ensuring user interactions
/// correctly update the application settings and trigger service calls.
/// </summary>
public class SettingsViewModelTests
{
    /// <summary>
    /// Mocked settings service used to verify updates from the view model.
    /// </summary>
    private readonly Mock<IAppSettingsService> _mockAppSettings;

    /// <summary>
    /// Mocked file picker used by browse commands.
    /// </summary>
    private readonly Mock<IFilePickerService> _mockFilePicker;

    /// <summary>
    /// View model under test configured with mocked dependencies.
    /// </summary>
    private readonly SettingsViewModel _viewModel;

    /// <summary>
    /// Initializes the view model with mocked dependencies and default properties.
    /// </summary>
    public SettingsViewModelTests()
    {
        _mockAppSettings = new Mock<IAppSettingsService>();
        _mockAppSettings.SetupAllProperties();
        _mockFilePicker = new Mock<IFilePickerService>();
        _viewModel = new SettingsViewModel(_mockAppSettings.Object, _mockFilePicker.Object);
    }

    /// <summary>
    /// Verifies that changing the StartWithWindows property on the view model
    /// correctly updates the corresponding setting in the application settings service.
    /// </summary>
    [Fact]
    public void StartWithWindows_ShouldUpdateService_WhenChanged()
    {
        // Arrange
        _mockAppSettings.SetupProperty(x => x.StartWithWindows, false);

        // Act
        _viewModel.StartWithWindows = true;

        // Assert
        _mockAppSettings.VerifySet(x => x.StartWithWindows = true, Times.Once);
        Assert.True(_viewModel.StartWithWindows);
    }

    /// <summary>
    /// Verifies that the BrowseDownloadPathCommand correctly updates the driver download path
    /// when the user successfully picks a folder through the file picker.
    /// </summary>
    [Fact]
    public async Task BrowseDownloadPathCommand_ShouldUpdatePath_WhenFolderPicked()
    {
        // Arrange
        var expectedPath = @"C:\Downloads\Drivers";
        _mockFilePicker.Setup(x => x.PickSingleFolderAsync(It.IsAny<string>(), It.IsAny<string?>()))
            .ReturnsAsync(expectedPath);

        // Act
        await _viewModel.BrowseDownloadPathCommand.ExecuteAsync(null);

        // Assert
        _mockAppSettings.VerifySet(x => x.DriverDownloadPath = expectedPath, Times.Once);
        Assert.Equal(expectedPath, _viewModel.DriverDownloadPath);
    }

    /// <summary>
    /// Verifies that the BrowseDownloadPathCommand does not update the download path
    /// in the service when the user cancels the folder selection dialog.
    /// </summary>
    [Fact]
    public async Task BrowseDownloadPathCommand_ShouldNotUpdate_WhenCancelled()
    {
        // Arrange
        _mockFilePicker.Setup(x => x.PickSingleFolderAsync(It.IsAny<string>(), It.IsAny<string?>()))
            .ReturnsAsync((string?)null); // Simulator user cancel

        // Act
        await _viewModel.BrowseDownloadPathCommand.ExecuteAsync(null);

        // Assert
        _mockAppSettings.VerifySet(x => x.DriverDownloadPath = It.IsAny<string>(), Times.Never);
    }
}
