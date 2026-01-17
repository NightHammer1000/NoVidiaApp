using System.Net;
using System.Text;
using System.Text.Json;
using Moq;
using Microsoft.Extensions.Logging;
using Moq.Protected;
using NoVidiaApp.Core.Models;
using NoVidiaApp.Core.Services;

namespace NoVidiaApp.Tests.Services;

/// <summary>
/// Tests for <see cref="DriverUpdateService"/> using mocked HTTP responses to verify
/// driver update detection, parsing, and installer launching behavior.
/// </summary>
public sealed class DriverUpdateServiceTests
{
    /// <summary>
    /// Mock handler that intercepts HTTP requests made by the service.
    /// </summary>
    private readonly Mock<HttpMessageHandler> _mockHandler;

    /// <summary>
    /// HTTP client configured with the mocked message handler.
    /// </summary>
    private readonly HttpClient _httpClient;

    /// <summary>
    /// Service instance under test.
    /// </summary>
    private readonly DriverUpdateService _service;

    /// <summary>
    /// Initializes the service with a mocked HTTP client factory and logger.
    /// </summary>
    public DriverUpdateServiceTests()
    {
        _mockHandler = new Mock<HttpMessageHandler>();
        _httpClient = new HttpClient(_mockHandler.Object)
        {
            Timeout = TimeSpan.FromSeconds(30)
        };

        var mockFactory = new Mock<IHttpClientFactory>();
        mockFactory.Setup(x => x.CreateClient(It.IsAny<string>())).Returns(_httpClient);

        var mockLogger = new Mock<ILogger<DriverUpdateService>>();

        _service = new DriverUpdateService(mockFactory.Object, mockLogger.Object);
    }

    #region CheckForUpdateAsync Tests

    /// <summary>
    /// Verifies that <see cref="DriverUpdateService.CheckForUpdateAsync"/> returns null
    /// when the provided GPU information lacks a product family ID required for the lookup.
    /// </summary>
    [Fact]
    public async Task CheckForUpdateAsync_WhenGpuHasNoProductFamilyId_ReturnsNull()
    {
        // Arrange
        var gpu = new GpuInfo
        {
            Name = "GeForce RTX 4090",
            VendorId = "10DE",
            DeviceId = "2684",
            ProductFamilyId = null, // No product family ID
            InstalledDriverVersion = "566.14",
            IsNotebook = false,
            IsDchDriver = true
        };
        var os = new OsInfo { OsId = 135, Name = "Windows 11", Is64Bit = true };

        // Act
        var result = await _service.CheckForUpdateAsync(gpu, os);

        // Assert
        Assert.Null(result);
    }

    /// <summary>
    /// Verifies that <see cref="DriverUpdateService.CheckForUpdateAsync"/> correctly parses
    /// a valid JSON response from the NVIDIA API and returns populated update information.
    /// </summary>
    [Fact]
    public async Task CheckForUpdateAsync_WhenApiReturnsValidDriver_ReturnsUpdateInfo()
    {
        // Arrange
        var gpu = new GpuInfo
        {
            Name = "GeForce RTX 4090",
            VendorId = "10DE",
            DeviceId = "2684",
            ProductFamilyId = 949,
            InstalledDriverVersion = "560.00",
            IsNotebook = false,
            IsDchDriver = true
        };
        var os = new OsInfo { OsId = 135, Name = "Windows 11", Is64Bit = true };

        var apiResponse = """
        {
            "Success": 1,
            "IDS": [{
                "downloadInfo": {
                    "Version": "566.14",
                    "DownloadURL": "https://us.download.nvidia.com/Windows/566.14/566.14-desktop-win10-win11-64bit-international-dch-whql.exe",
                    "ReleaseDateTime": "2024-11-26"
                }
            }]
        }
        """;

        SetupMockResponse(apiResponse);
        SetupHeadResponse(500_000_000); // 500MB

        // Act
        var result = await _service.CheckForUpdateAsync(gpu, os);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("566.14", result.Version);
        Assert.True(result.IsUpdateAvailable);
        Assert.Equal("560.00", result.InstalledVersion);
        Assert.Contains("https://", result.DownloadUrl);
        Assert.Equal("Game Ready Driver", result.DriverType);
        Assert.Equal("Desktop", result.Platform);
    }

    /// <summary>
    /// Verifies that <see cref="DriverUpdateService.CheckForUpdateAsync"/> correctly identifies
    /// when the latest available version matches the currently installed version.
    /// </summary>
    [Fact]
    public async Task CheckForUpdateAsync_WhenVersionsMatch_ReturnsNotUpdateAvailable()
    {
        // Arrange
        var gpu = new GpuInfo
        {
            Name = "GeForce RTX 4090",
            VendorId = "10DE",
            DeviceId = "2684",
            ProductFamilyId = 949,
            InstalledDriverVersion = "566.14", // Same version
            IsNotebook = false,
            IsDchDriver = true
        };
        var os = new OsInfo { OsId = 135, Name = "Windows 11", Is64Bit = true };

        var apiResponse = """
        {
            "Success": 1,
            "IDS": [{
                "downloadInfo": {
                    "Version": "566.14",
                    "DownloadURL": "https://download.nvidia.com/driver.exe",
                    "ReleaseDateTime": "2024-11-26"
                }
            }]
        }
        """;

        SetupMockResponse(apiResponse);
        SetupHeadResponse(500_000_000);

        // Act
        var result = await _service.CheckForUpdateAsync(gpu, os);

        // Assert
        Assert.NotNull(result);
        Assert.False(result.IsUpdateAvailable);
    }

    /// <summary>
    /// Verifies that <see cref="DriverUpdateService.CheckForUpdateAsync"/> returns null
    /// when the NVIDIA API explicitly returns a failure status.
    /// </summary>
    [Fact]
    public async Task CheckForUpdateAsync_WhenApiReturnsFailure_ReturnsNull()
    {
        // Arrange
        var gpu = new GpuInfo
        {
            Name = "GeForce RTX 4090",
            VendorId = "10DE",
            DeviceId = "2684",
            ProductFamilyId = 949,
            InstalledDriverVersion = "566.14",
            IsNotebook = false,
            IsDchDriver = true
        };
        var os = new OsInfo { OsId = 135, Name = "Windows 11", Is64Bit = true };

        var apiResponse = """{ "Success": 0 }""";
        SetupMockResponse(apiResponse);

        // Act
        var result = await _service.CheckForUpdateAsync(gpu, os);

        // Assert
        Assert.Null(result);
    }

    /// <summary>
    /// Verifies that the service can handle API responses where the success flag is
    /// returned as a string "1" instead of a number.
    /// </summary>
    [Fact]
    public async Task CheckForUpdateAsync_WhenApiReturnsStringSuccess_ParsesCorrectly()
    {
        // Arrange - API sometimes returns "1" as string instead of number
        var gpu = new GpuInfo
        {
            Name = "GeForce RTX 4090",
            VendorId = "10DE",
            DeviceId = "2684",
            ProductFamilyId = 949,
            InstalledDriverVersion = "560.00",
            IsNotebook = false,
            IsDchDriver = true
        };
        var os = new OsInfo { OsId = 135, Name = "Windows 11", Is64Bit = true };

        var apiResponse = """
        {
            "Success": "1",
            "IDS": [{
                "downloadInfo": {
                    "Version": "566.14",
                    "DownloadURL": "https://download.nvidia.com/driver.exe",
                    "ReleaseDateTime": "2024-11-26"
                }
            }]
        }
        """;

        SetupMockResponse(apiResponse);
        SetupHeadResponse(500_000_000);

        // Act
        var result = await _service.CheckForUpdateAsync(gpu, os);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("566.14", result.Version);
    }

    /// <summary>
    /// Verifies that <see cref="DriverUpdateService.CheckForUpdateAsync"/> correctly identifies
    /// the driver type when Studio Drivers are requested.
    /// </summary>
    [Fact]
    public async Task CheckForUpdateAsync_StudioDriver_SetsCorrectDriverType()
    {
        // Arrange
        var gpu = new GpuInfo
        {
            Name = "GeForce RTX 4090",
            VendorId = "10DE",
            DeviceId = "2684",
            ProductFamilyId = 949,
            InstalledDriverVersion = "560.00",
            IsNotebook = false,
            IsDchDriver = true
        };
        var os = new OsInfo { OsId = 135, Name = "Windows 11", Is64Bit = true };

        var apiResponse = """
        {
            "Success": 1,
            "IDS": [{
                "downloadInfo": {
                    "Version": "566.14",
                    "DownloadURL": "https://download.nvidia.com/driver.exe",
                    "ReleaseDateTime": "2024-11-26"
                }
            }]
        }
        """;

        SetupMockResponse(apiResponse);
        SetupHeadResponse(500_000_000);

        // Act
        var result = await _service.CheckForUpdateAsync(gpu, os, preferStudioDriver: true);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("Studio Driver", result.DriverType);
    }

    /// <summary>
    /// Verifies that <see cref="DriverUpdateService.CheckForUpdateAsync"/> correctly sets the
    /// platform to Notebook when checking for a mobile GPU.
    /// </summary>
    [Fact]
    public async Task CheckForUpdateAsync_NotebookGpu_SetsCorrectPlatform()
    {
        // Arrange
        var gpu = new GpuInfo
        {
            Name = "GeForce RTX 4090",
            VendorId = "10DE",
            DeviceId = "2684",
            ProductFamilyId = 949,
            InstalledDriverVersion = "560.00",
            IsNotebook = true, // Notebook GPU
            IsDchDriver = true
        };
        var os = new OsInfo { OsId = 135, Name = "Windows 11", Is64Bit = true };

        var apiResponse = """
        {
            "Success": 1,
            "IDS": [{
                "downloadInfo": {
                    "Version": "566.14",
                    "DownloadURL": "https://download.nvidia.com/driver.exe",
                    "ReleaseDateTime": "2024-11-26"
                }
            }]
        }
        """;

        SetupMockResponse(apiResponse);
        SetupHeadResponse(500_000_000);

        // Act
        var result = await _service.CheckForUpdateAsync(gpu, os);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("Notebook", result.Platform);
    }

    /// <summary>
    /// Verifies that the service automatically converts insecure HTTP download URLs
    /// to secure HTTPS and uses the international download domain.
    /// </summary>
    [Fact]
    public async Task CheckForUpdateAsync_HttpUrl_ConvertsToHttps()
    {
        // Arrange
        var gpu = new GpuInfo
        {
            Name = "GeForce RTX 4090",
            VendorId = "10DE",
            DeviceId = "2684",
            ProductFamilyId = 949,
            InstalledDriverVersion = "560.00",
            IsNotebook = false,
            IsDchDriver = true
        };
        var os = new OsInfo { OsId = 135, Name = "Windows 11", Is64Bit = true };

        var apiResponse = """
        {
            "Success": 1,
            "IDS": [{
                "downloadInfo": {
                    "Version": "566.14",
                    "DownloadURL": "http://us.download.nvidia.com/driver.exe",
                    "ReleaseDateTime": "2024-11-26"
                }
            }]
        }
        """;

        SetupMockResponse(apiResponse);
        SetupHeadResponse(500_000_000);

        // Act
        var result = await _service.CheckForUpdateAsync(gpu, os);

        // Assert
        Assert.NotNull(result);
        Assert.StartsWith("https://", result.DownloadUrl);
        Assert.Contains("international.download.nvidia.com", result.DownloadUrl);
    }

    /// <summary>
    /// Verifies that <see cref="DriverUpdateService.CheckForUpdateAsync"/> returns null
    /// when an HTTP network error occurs during the API request.
    /// </summary>
    [Fact]
    public async Task CheckForUpdateAsync_WhenHttpRequestFails_ReturnsNull()
    {
        // Arrange
        var gpu = new GpuInfo
        {
            Name = "GeForce RTX 4090",
            VendorId = "10DE",
            DeviceId = "2684",
            ProductFamilyId = 949,
            InstalledDriverVersion = "566.14",
            IsNotebook = false,
            IsDchDriver = true
        };
        var os = new OsInfo { OsId = 135, Name = "Windows 11", Is64Bit = true };

        _mockHandler.Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("Network error"));

        // Act
        var result = await _service.CheckForUpdateAsync(gpu, os);

        // Assert
        Assert.Null(result);
    }

    #endregion

    #region LaunchInstallerAsync Tests

    /// <summary>
    /// Verifies that <see cref="DriverUpdateService.LaunchInstallerAsync"/> throws a
    /// <see cref="FileNotFoundException"/> when provided with a path to a file that does not exist.
    /// </summary>
    [Fact]
    public async Task LaunchInstallerAsync_WhenFileNotFound_ThrowsFileNotFoundException()
    {
        // Arrange
        var nonExistentPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "fake.exe");

        // Act & Assert
        await Assert.ThrowsAsync<FileNotFoundException>(() =>
            _service.LaunchInstallerAsync(nonExistentPath));
    }

    #endregion

    #region Helper Methods

    /// <summary>
    /// Configures the mocked handler to return a JSON response for GET requests.
    /// </summary>
    /// <param name="content">Serialized JSON payload to return.</param>
    /// <param name="statusCode">Status code to return with the response.</param>
    private void SetupMockResponse(string content, HttpStatusCode statusCode = HttpStatusCode.OK)
    {
        _mockHandler.Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.Is<HttpRequestMessage>(r => r.Method == HttpMethod.Get),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage
            {
                StatusCode = statusCode,
                Content = new StringContent(content, Encoding.UTF8, "application/json")
            });
    }

    /// <summary>
    /// Configures the mocked handler to return a content length for HEAD requests.
    /// </summary>
    /// <param name="contentLength">Content length in bytes to report.</param>
    private void SetupHeadResponse(long contentLength)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK);
        response.Content.Headers.ContentLength = contentLength;

        _mockHandler.Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.Is<HttpRequestMessage>(r => r.Method == HttpMethod.Head),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(response);
    }

    #endregion
}
