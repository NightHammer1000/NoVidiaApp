#nullable enable

using System.IO.Compression;
using System.Net;
using System.Text;
using Microsoft.Extensions.Logging;
using Moq;
using Moq.Protected;
using NoVidiaApp.Core.Models;
using NoVidiaApp.Core.Models.Retro;
using NoVidiaApp.Core.Services;

namespace NoVidiaApp.Tests.Retro;

/// <summary>
/// Tests for <see cref="RetroToolService"/> using mocked HTTP responses.
/// </summary>
public sealed class RetroToolServiceTests : IDisposable
{
    private readonly Mock<HttpMessageHandler> _mockHandler;
    private readonly HttpClient _httpClient;
    private readonly Mock<IHttpClientFactory> _mockFactory;
    private readonly Mock<ILogger<RetroToolService>> _mockLogger;
    private readonly string _testBasePath;
    private readonly RetroToolService _service;

    public RetroToolServiceTests()
    {
        _mockHandler = new Mock<HttpMessageHandler>();
        _httpClient = new HttpClient(_mockHandler.Object)
        {
            Timeout = TimeSpan.FromSeconds(30)
        };

        _mockFactory = new Mock<IHttpClientFactory>();
        _mockFactory.Setup(x => x.CreateClient(It.IsAny<string>())).Returns(_httpClient);

        _mockLogger = new Mock<ILogger<RetroToolService>>();

        // Use temp directory for tests
        _testBasePath = Path.Combine(Path.GetTempPath(), "NoVidiaApp_Tests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_testBasePath);

        _service = new RetroToolService(_mockFactory.Object, _mockLogger.Object, _testBasePath);
    }

    public void Dispose()
    {
        _httpClient.Dispose();
        // Cleanup test directory
        if (Directory.Exists(_testBasePath))
        {
            try { Directory.Delete(_testBasePath, recursive: true); }
            catch { /* Ignore cleanup errors */ }
        }
    }

    #region GetAvailableVersionsAsync Tests

    /// <summary>
    /// Verifies that GetAvailableVersionsAsync returns DXVK releases from GitHub API.
    /// </summary>
    [Fact]
    public async Task GetAvailableVersions_ReturnsDxvkReleases()
    {
        // Arrange
        var apiResponse = """
        [
            {
                "tag_name": "v2.4",
                "published_at": "2024-01-15T12:00:00Z",
                "prerelease": false,
                "assets": [
                    {
                        "name": "dxvk-2.4.tar.gz",
                        "browser_download_url": "https://github.com/doitsujin/dxvk/releases/download/v2.4/dxvk-2.4.tar.gz",
                        "size": 5000000
                    },
                    {
                        "name": "dxvk-native-2.4.tar.gz",
                        "browser_download_url": "https://github.com/doitsujin/dxvk/releases/download/v2.4/dxvk-native-2.4.tar.gz",
                        "size": 4000000
                    }
                ]
            },
            {
                "tag_name": "v2.3.1",
                "published_at": "2023-12-01T10:00:00Z",
                "prerelease": false,
                "assets": [
                    {
                        "name": "dxvk-2.3.1.tar.gz",
                        "browser_download_url": "https://github.com/doitsujin/dxvk/releases/download/v2.3.1/dxvk-2.3.1.tar.gz",
                        "size": 4800000
                    }
                ]
            }
        ]
        """;

        SetupMockResponse("https://api.github.com/repos/doitsujin/dxvk/releases", apiResponse);

        // Act
        var result = await _service.GetAvailableVersionsAsync(RetroTool.Dxvk);

        // Assert
        Assert.NotEmpty(result);
        Assert.Equal(2, result.Count);
        Assert.Equal("v2.4", result[0].Version);
        Assert.Equal("v2.3.1", result[1].Version);
        Assert.All(result, v => Assert.Equal(RetroTool.Dxvk, v.Tool));
        Assert.All(result, v => Assert.Contains("dxvk", v.DownloadUrl, StringComparison.OrdinalIgnoreCase));
        // Verify native assets are excluded
        Assert.All(result, v => Assert.DoesNotContain("native", v.DownloadUrl, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Verifies that GetAvailableVersionsAsync returns dgVoodoo2 releases from GitHub API.
    /// </summary>
    [Fact]
    public async Task GetAvailableVersions_ReturnsDgVoodooReleases()
    {
        // Arrange
        var apiResponse = """
        [
            {
                "tag_name": "v2.82",
                "published_at": "2024-02-20T14:00:00Z",
                "prerelease": false,
                "assets": [
                    {
                        "name": "dgVoodoo2_82.zip",
                        "browser_download_url": "https://github.com/dege-diosg/dgVoodoo2/releases/download/v2.82/dgVoodoo2_82.zip",
                        "size": 3000000
                    },
                    {
                        "name": "dgVoodoo2_82_dbg.zip",
                        "browser_download_url": "https://github.com/dege-diosg/dgVoodoo2/releases/download/v2.82/dgVoodoo2_82_dbg.zip",
                        "size": 5000000
                    },
                    {
                        "name": "dgVoodoo2_82_dev.zip",
                        "browser_download_url": "https://github.com/dege-diosg/dgVoodoo2/releases/download/v2.82/dgVoodoo2_82_dev.zip",
                        "size": 6000000
                    }
                ]
            }
        ]
        """;

        SetupMockResponse("https://api.github.com/repos/dege-diosg/dgVoodoo2/releases", apiResponse);

        // Act
        var result = await _service.GetAvailableVersionsAsync(RetroTool.DgVoodoo);

        // Assert
        Assert.NotEmpty(result);
        Assert.Single(result);
        Assert.Equal("v2.82", result[0].Version);
        Assert.Equal(RetroTool.DgVoodoo, result[0].Tool);
        // Verify debug and dev assets are excluded
        Assert.DoesNotContain("_dbg", result[0].DownloadUrl);
        Assert.DoesNotContain("_dev", result[0].DownloadUrl);
    }

    #endregion

    #region DownloadVersionAsync Tests

    /// <summary>
    /// Verifies that DownloadVersionAsync extracts to the correct folder structure.
    /// </summary>
    [Fact]
    public async Task DownloadVersion_ExtractsToCorrectFolder()
    {
        // Arrange
        var version = new RetroToolVersion
        {
            Tool = RetroTool.DgVoodoo,
            Version = "v2.82",
            Architecture = ProcessorArchitecture.X64,
            DownloadUrl = "https://github.com/test/dgVoodoo2_82.zip",
            FileSizeBytes = 1000,
            Sha256Hash = "",
            ReleaseDate = DateTime.UtcNow
        };

        // Create a mock zip with proper structure
        var zipBytes = CreateMockDgVoodooZip();
        SetupMockDownloadResponse(version.DownloadUrl, zipBytes);

        // Act
        await _service.DownloadVersionAsync(version);

        // Assert
        var versionPath = _service.GetVersionPath(RetroTool.DgVoodoo, "v2.82");
        Assert.True(Directory.Exists(versionPath));
        // Check normalized layout - MS folder should be at root, not nested
        Assert.True(Directory.Exists(Path.Combine(versionPath, "MS")));
    }

    /// <summary>
    /// Verifies that DownloadVersionAsync reports progress correctly.
    /// </summary>
    [Fact]
    public async Task DownloadVersion_ReportsProgress()
    {
        // Arrange
        var version = new RetroToolVersion
        {
            Tool = RetroTool.DgVoodoo,
            Version = "v2.82",
            Architecture = ProcessorArchitecture.X64,
            DownloadUrl = "https://github.com/test/dgVoodoo2_82.zip",
            FileSizeBytes = 1000,
            Sha256Hash = "",
            ReleaseDate = DateTime.UtcNow
        };

        var zipBytes = CreateMockDgVoodooZip();
        SetupMockDownloadResponse(version.DownloadUrl, zipBytes);

        var progressReports = new List<DownloadProgress>();
        var progress = new Progress<DownloadProgress>(p => progressReports.Add(p));

        // Act
        await _service.DownloadVersionAsync(version, progress);

        // Assert
        Assert.NotEmpty(progressReports);
        Assert.Contains(progressReports, p => p.State == DownloadState.Downloading);
        Assert.Contains(progressReports, p => p.State == DownloadState.Completed);
    }

    /// <summary>
    /// CRITICAL: Verifies that extraction normalizes layout by stripping top-level folder.
    /// </summary>
    [Fact]
    public async Task DownloadVersion_NormalizesLayout_StripsTopLevelFolder()
    {
        // Arrange
        var version = new RetroToolVersion
        {
            Tool = RetroTool.Dxvk,
            Version = "v2.4",
            Architecture = ProcessorArchitecture.X64,
            DownloadUrl = "https://github.com/test/dxvk-2.4.tar.gz",
            FileSizeBytes = 1000,
            Sha256Hash = "",
            ReleaseDate = DateTime.UtcNow
        };

        // Create mock tar.gz with nested structure: dxvk-2.4/x64/d3d9.dll
        var tarGzBytes = CreateMockDxvkTarGz("dxvk-2.4");
        SetupMockDownloadResponse(version.DownloadUrl, tarGzBytes);

        // Act
        await _service.DownloadVersionAsync(version);

        // Assert
        var versionPath = _service.GetVersionPath(RetroTool.Dxvk, "v2.4");
        
        // CRITICAL: x64 folder should be at root, NOT nested under dxvk-2.4
        Assert.True(File.Exists(Path.Combine(versionPath, "x64", "d3d9.dll")), 
            "d3d9.dll should exist at {versionPath}/x64/d3d9.dll");
        
        // CRITICAL: No folder named dxvk-2.4 should exist at versionPath
        Assert.False(Directory.Exists(Path.Combine(versionPath, "dxvk-2.4")),
            "Top-level folder 'dxvk-2.4' should be stripped during extraction");
    }

    /// <summary>
    /// Security test: Verifies that path traversal attacks are blocked.
    /// </summary>
    [Fact]
    public async Task DownloadVersion_ThrowsOnPathTraversal()
    {
        // Arrange
        var version = new RetroToolVersion
        {
            Tool = RetroTool.DgVoodoo,
            Version = "v2.82",
            Architecture = ProcessorArchitecture.X64,
            DownloadUrl = "https://github.com/test/evil.zip",
            FileSizeBytes = 1000,
            Sha256Hash = "",
            ReleaseDate = DateTime.UtcNow
        };

        // Create a malicious zip with path traversal entry
        var zipBytes = CreateMaliciousZipWithPathTraversal();
        SetupMockDownloadResponse(version.DownloadUrl, zipBytes);

        // Act & Assert
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.DownloadVersionAsync(version));
        
        Assert.Contains("Path traversal", ex.Message, StringComparison.OrdinalIgnoreCase);
        
        // Verify no file was written outside destPath
        var parentPath = Path.GetDirectoryName(_testBasePath)!;
        Assert.False(File.Exists(Path.Combine(parentPath, "evil.dll")));
    }

    #endregion

    #region GetDownloadedVersionsAsync Tests

    /// <summary>
    /// Verifies that GetDownloadedVersionsAsync returns locally cached versions.
    /// </summary>
    [Fact]
    public async Task GetDownloadedVersions_ReturnsLocalVersions()
    {
        // Arrange - Create some version folders manually with proper structure
        var dxvkPath = Path.Combine(_testBasePath, "RetroTools", "dxvk");
        var v24Path = Path.Combine(dxvkPath, "v2.4", "x64");
        var v231Path = Path.Combine(dxvkPath, "v2.3.1", "x64");
        Directory.CreateDirectory(v24Path);
        Directory.CreateDirectory(v231Path);
        
        // Create marker files to indicate valid downloads
        File.WriteAllText(Path.Combine(v24Path, "d3d9.dll"), "dummy");
        File.WriteAllText(Path.Combine(v231Path, "d3d9.dll"), "dummy");

        // Act
        var result = await _service.GetDownloadedVersionsAsync(RetroTool.Dxvk);

        // Assert
        Assert.Equal(2, result.Count);
        Assert.Contains(result, v => v.Version == "v2.4");
        Assert.Contains(result, v => v.Version == "v2.3.1");
    }

    #endregion

    #region DeleteVersionAsync Tests

    /// <summary>
    /// Verifies that DeleteVersionAsync removes the version folder.
    /// </summary>
    [Fact]
    public async Task DeleteVersion_RemovesFolder()
    {
        // Arrange - Create a version folder
        var versionPath = Path.Combine(_testBasePath, "RetroTools", "dxvk", "v2.4");
        Directory.CreateDirectory(versionPath);
        File.WriteAllText(Path.Combine(versionPath, "test.dll"), "dummy");

        // Act
        await _service.DeleteVersionAsync(RetroTool.Dxvk, "v2.4");

        // Assert
        Assert.False(Directory.Exists(versionPath));
    }

    #endregion

    #region Helper Methods

    private void SetupMockResponse(string url, string content, HttpStatusCode statusCode = HttpStatusCode.OK)
    {
        _mockHandler.Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.Is<HttpRequestMessage>(r => 
                    r.Method == HttpMethod.Get && 
                    r.RequestUri != null && 
                    r.RequestUri.ToString().StartsWith(url)),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage
            {
                StatusCode = statusCode,
                Content = new StringContent(content, Encoding.UTF8, "application/json")
            });
    }

    private void SetupMockDownloadResponse(string url, byte[] content)
    {
        _mockHandler.Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.Is<HttpRequestMessage>(r => 
                    r.Method == HttpMethod.Get && 
                    r.RequestUri != null && 
                    r.RequestUri.ToString() == url),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(() =>
            {
                var response = new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new ByteArrayContent(content)
                };
                response.Content.Headers.ContentLength = content.Length;
                return response;
            });
    }

    /// <summary>
    /// Creates a mock dgVoodoo2 zip with proper structure.
    /// Structure: dgVoodoo2_82/MS/x86/ddraw.dll, dgVoodoo2_82/MS/x64/ddraw.dll
    /// </summary>
    private static byte[] CreateMockDgVoodooZip()
    {
        using var ms = new MemoryStream();
        using (var archive = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            // Add files with top-level folder that should be stripped
            var entry1 = archive.CreateEntry("dgVoodoo2_82/MS/x86/ddraw.dll");
            using (var writer = new StreamWriter(entry1.Open()))
                writer.Write("dummy x86 dll");

            var entry2 = archive.CreateEntry("dgVoodoo2_82/MS/x64/ddraw.dll");
            using (var writer = new StreamWriter(entry2.Open()))
                writer.Write("dummy x64 dll");
        }
        return ms.ToArray();
    }

    /// <summary>
    /// Creates a mock DXVK tar.gz with proper structure.
    /// Structure: {topFolder}/x32/d3d9.dll, {topFolder}/x64/d3d9.dll
    /// </summary>
    private static byte[] CreateMockDxvkTarGz(string topFolder)
    {
        using var ms = new MemoryStream();
        using (var gzip = new System.IO.Compression.GZipStream(ms, CompressionMode.Compress, leaveOpen: true))
        {
            // Write a minimal tar archive
            // TAR format: 512-byte header blocks followed by file content (padded to 512)
            WriteTarEntry(gzip, $"{topFolder}/x32/d3d9.dll", "dummy x32 dll content");
            WriteTarEntry(gzip, $"{topFolder}/x64/d3d9.dll", "dummy x64 dll content");
            
            // Write two empty blocks to mark end of archive
            var emptyBlock = new byte[512];
            gzip.Write(emptyBlock, 0, 512);
            gzip.Write(emptyBlock, 0, 512);
        }
        return ms.ToArray();
    }

    private static void WriteTarEntry(Stream stream, string name, string content)
    {
        var contentBytes = Encoding.UTF8.GetBytes(content);
        var header = new byte[512];
        
        // Name (0-99)
        var nameBytes = Encoding.ASCII.GetBytes(name);
        Array.Copy(nameBytes, 0, header, 0, Math.Min(nameBytes.Length, 100));
        
        // Mode (100-107) - 0644
        Encoding.ASCII.GetBytes("0000644\0").CopyTo(header, 100);
        
        // UID (108-115)
        Encoding.ASCII.GetBytes("0000000\0").CopyTo(header, 108);
        
        // GID (116-123)
        Encoding.ASCII.GetBytes("0000000\0").CopyTo(header, 116);
        
        // Size (124-135) - octal
        var sizeOctal = Convert.ToString(contentBytes.Length, 8).PadLeft(11, '0') + "\0";
        Encoding.ASCII.GetBytes(sizeOctal).CopyTo(header, 124);
        
        // Mtime (136-147)
        Encoding.ASCII.GetBytes("00000000000\0").CopyTo(header, 136);
        
        // Checksum placeholder (148-155) - spaces
        for (int i = 148; i < 156; i++) header[i] = 0x20;
        
        // Type flag (156) - '0' for regular file
        header[156] = (byte)'0';
        
        // Calculate checksum
        int checksum = 0;
        for (int i = 0; i < 512; i++) checksum += header[i];
        var checksumStr = Convert.ToString(checksum, 8).PadLeft(6, '0') + "\0 ";
        Encoding.ASCII.GetBytes(checksumStr).CopyTo(header, 148);
        
        stream.Write(header, 0, 512);
        stream.Write(contentBytes, 0, contentBytes.Length);
        
        // Pad to 512-byte boundary
        var padding = 512 - (contentBytes.Length % 512);
        if (padding < 512)
        {
            stream.Write(new byte[padding], 0, padding);
        }
    }

    /// <summary>
    /// Creates a malicious zip with path traversal entry.
    /// The entry has a top-level folder (to pass the stripping logic) but then traverses up.
    /// </summary>
    private static byte[] CreateMaliciousZipWithPathTraversal()
    {
        using var ms = new MemoryStream();
        using (var archive = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            // Attempt path traversal - has top-level folder but then goes up
            var entry = archive.CreateEntry("dgVoodoo2_82/../../evil.dll");
            using (var writer = new StreamWriter(entry.Open()))
                writer.Write("malicious content");
        }
        return ms.ToArray();
    }

    #endregion
}
