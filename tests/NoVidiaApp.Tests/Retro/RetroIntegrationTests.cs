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
using NoVidiaApp.Core.Services.Retro;

namespace NoVidiaApp.Tests.Retro;

/// <summary>
/// End-to-end integration tests for the Retro tool workflow.
/// Exercises the complete flow: Download → Analyze → Inject → Remove.
/// Uses real temp directories with mocked HTTP for GitHub API calls.
/// </summary>
/// <remarks>
/// MANUAL VERIFICATION PROCEDURE:
/// 1. Create a test folder: C:\TestGame
/// 2. Copy a real game.exe to the folder
/// 3. Run RetroToolService.DownloadVersionAsync for DXVK
/// 4. Run RetroInjectionService.InjectAsync
/// 5. Verify DLLs and config exist in C:\TestGame
/// 6. Run RetroInjectionService.RemoveAsync
/// 7. Verify cleanup successful
/// </remarks>
public sealed class RetroIntegrationTests : IDisposable
{
    private readonly string _tempRoot;
    private readonly string _gameFolder;
    private readonly string _toolBasePath;
    private readonly string _stateFilePath;
    
    private readonly Mock<HttpMessageHandler> _mockHandler;
    private readonly HttpClient _httpClient;
    private readonly Mock<IHttpClientFactory> _mockFactory;
    private readonly Mock<ILogger<RetroToolService>> _mockToolLogger;
    private readonly Mock<ILogger<RetroInjectionService>> _mockInjectionLogger;
    
    private readonly RetroToolService _toolService;
    private readonly RetroInjectionService _injectionService;
    private readonly PeAnalyzer _peAnalyzer;
    private readonly DxvkConfigGenerator _dxvkConfigGenerator;
    private readonly DgVoodooConfigGenerator _dgVoodooConfigGenerator;

    public RetroIntegrationTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"NoVidiaIntegrationTests_{Guid.NewGuid():N}");
        _gameFolder = Path.Combine(_tempRoot, "Game");
        _toolBasePath = Path.Combine(_tempRoot, "Tools");
        _stateFilePath = Path.Combine(_tempRoot, "state", "retro-state.json");

        Directory.CreateDirectory(_gameFolder);
        Directory.CreateDirectory(_toolBasePath);

        // Setup mocked HTTP
        _mockHandler = new Mock<HttpMessageHandler>();
        _httpClient = new HttpClient(_mockHandler.Object)
        {
            Timeout = TimeSpan.FromSeconds(30)
        };

        _mockFactory = new Mock<IHttpClientFactory>();
        _mockFactory.Setup(x => x.CreateClient(It.IsAny<string>())).Returns(_httpClient);

        _mockToolLogger = new Mock<ILogger<RetroToolService>>();
        _mockInjectionLogger = new Mock<ILogger<RetroInjectionService>>();

        // Initialize services
        _toolService = new RetroToolService(_mockFactory.Object, _mockToolLogger.Object, _toolBasePath);
        _peAnalyzer = new PeAnalyzer();
        _dxvkConfigGenerator = new DxvkConfigGenerator();
        _dgVoodooConfigGenerator = new DgVoodooConfigGenerator();

        _injectionService = new RetroInjectionService(
            _toolService,
            _peAnalyzer,
            _dxvkConfigGenerator,
            _dgVoodooConfigGenerator,
            _mockInjectionLogger.Object,
            _stateFilePath);
    }

    public void Dispose()
    {
        _httpClient.Dispose();
        try
        {
            if (Directory.Exists(_tempRoot))
                Directory.Delete(_tempRoot, recursive: true);
        }
        catch
        {
            // Ignore cleanup errors
        }
    }

    /// <summary>
    /// Full end-to-end workflow test: Download → Analyze → Inject → Remove.
    /// Verifies all components work together correctly in a realistic scenario.
    /// </summary>
    [Fact]
    public async Task FullWorkflow_DownloadInjectRemove()
    {
        // ========================================
        // PHASE 1: SETUP - Create mock PE file
        // ========================================
        var peBytes = TestPeBuilder.CreateMinimalPe(0x8664, ["d3d9.dll"]);
        var exePath = Path.Combine(_gameFolder, "game.exe");
        File.WriteAllBytes(exePath, peBytes);

        // ========================================
        // PHASE 2: DOWNLOAD - Mock GitHub API and download
        // ========================================
        
        // Setup mock GitHub API response for version list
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
                    }
                ]
            }
        ]
        """;
        SetupMockResponse("https://api.github.com/repos/doitsujin/dxvk/releases", apiResponse);

        // Setup mock download response with synthetic tar.gz
        var tarGzBytes = CreateMockDxvkTarGz("dxvk-2.4");
        SetupMockDownloadResponse("https://github.com/doitsujin/dxvk/releases/download/v2.4/dxvk-2.4.tar.gz", tarGzBytes);

        // Get available versions
        var versions = await _toolService.GetAvailableVersionsAsync(RetroTool.Dxvk);
        Assert.NotEmpty(versions);
        Assert.Equal("v2.4", versions[0].Version);

        // Download version
        var progressReports = new List<DownloadProgress>();
        var progress = new Progress<DownloadProgress>(p => progressReports.Add(p));
        await _toolService.DownloadVersionAsync(versions[0], progress);

        // Verify extraction
        var versionPath = _toolService.GetVersionPath(RetroTool.Dxvk, "v2.4");
        Assert.True(Directory.Exists(versionPath), $"Version path should exist: {versionPath}");
        Assert.True(File.Exists(Path.Combine(versionPath, "x64", "d3d9.dll")), "d3d9.dll should exist in x64 folder");
        Assert.True(File.Exists(Path.Combine(versionPath, "x64", "dxgi.dll")), "dxgi.dll should exist in x64 folder");
        Assert.Contains(progressReports, p => p.State == DownloadState.Completed);

        // ========================================
        // PHASE 3: ANALYZE - Detect game requirements
        // ========================================
        var analysis = await _injectionService.AnalyzeGameAsync(exePath, RetroTool.Dxvk);
        
        Assert.Equal(ProcessorArchitecture.X64, analysis.Bitness);
        Assert.False(analysis.IsUwpGame);
        Assert.Empty(analysis.ConflictingDlls); // Clean folder, no conflicts

        // ========================================
        // PHASE 4: INJECT - Copy DLLs and generate config
        // ========================================
        var settings = new DxvkSettings
        {
            MaxFrameRate = 60,
            EnableHDR = false,
            SyncInterval = 1,
            SamplerAnisotropy = 16
        };

        // Use manual D3D selection since synthetic PE import table isn't fully parseable
        var injectResult = await _injectionService.InjectAsync(
            exePath, 
            RetroTool.Dxvk, 
            "v2.4", 
            settings, 
            ConflictResolution.BackupAndReplace,
            manualD3DSelection: "D3D9");

        Assert.True(injectResult.Success, $"Injection should succeed: {injectResult.ErrorMessage}");
        Assert.Contains("d3d9.dll", injectResult.InstalledDlls);
        Assert.Contains("dxgi.dll", injectResult.InstalledDlls);

        // Verify DLLs copied to game folder
        Assert.True(File.Exists(Path.Combine(_gameFolder, "d3d9.dll")), "d3d9.dll should be copied to game folder");
        Assert.True(File.Exists(Path.Combine(_gameFolder, "dxgi.dll")), "dxgi.dll should be copied to game folder");

        // Verify config generated
        Assert.NotNull(injectResult.ConfigPath);
        Assert.True(File.Exists(injectResult.ConfigPath), "Config file should exist");
        var configContent = File.ReadAllText(injectResult.ConfigPath);
        Assert.Contains("dxgi.maxFrameRate = 60", configContent);
        Assert.Contains("dxgi.syncInterval = 1", configContent);
        Assert.Contains("d3d11.samplerAnisotropy = 16", configContent);

        // Verify state file updated
        Assert.True(File.Exists(_stateFilePath), "State file should exist");
        var status = await _injectionService.GetStatusAsync(exePath);
        Assert.NotNull(status);
        Assert.Equal(RetroTool.Dxvk, status.Tool);
        Assert.Equal("v2.4", status.Version);
        Assert.Contains("d3d9.dll", status.InstalledDlls);

        // ========================================
        // PHASE 5: REMOVE - Clean up injection
        // ========================================
        await _injectionService.RemoveAsync(exePath, CleanupScope.DllsAndConfig);

        // Verify DLLs deleted
        Assert.False(File.Exists(Path.Combine(_gameFolder, "d3d9.dll")), "d3d9.dll should be deleted");
        Assert.False(File.Exists(Path.Combine(_gameFolder, "dxgi.dll")), "dxgi.dll should be deleted");

        // Verify config deleted
        Assert.False(File.Exists(injectResult.ConfigPath), "Config file should be deleted");

        // Verify state file updated (entry removed)
        var statusAfterRemove = await _injectionService.GetStatusAsync(exePath);
        Assert.Null(statusAfterRemove);
    }

    /// <summary>
    /// Tests the dgVoodoo2 workflow with ZIP extraction.
    /// </summary>
    [Fact]
    public async Task FullWorkflow_DgVoodoo_DownloadInjectRemove()
    {
        // Setup mock PE file
        var peBytes = TestPeBuilder.CreateMinimalPe(0x8664, ["d3d9.dll"]);
        var exePath = Path.Combine(_gameFolder, "game.exe");
        File.WriteAllBytes(exePath, peBytes);

        // Setup mock GitHub API response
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
                    }
                ]
            }
        ]
        """;
        SetupMockResponse("https://api.github.com/repos/dege-diosg/dgVoodoo2/releases", apiResponse);

        // Setup mock download response
        var zipBytes = CreateMockDgVoodooZip();
        SetupMockDownloadResponse("https://github.com/dege-diosg/dgVoodoo2/releases/download/v2.82/dgVoodoo2_82.zip", zipBytes);

        // Download
        var versions = await _toolService.GetAvailableVersionsAsync(RetroTool.DgVoodoo);
        Assert.NotEmpty(versions);
        await _toolService.DownloadVersionAsync(versions[0]);

        // Verify extraction
        var versionPath = _toolService.GetVersionPath(RetroTool.DgVoodoo, "v2.82");
        Assert.True(Directory.Exists(Path.Combine(versionPath, "MS", "x64")), "MS/x64 folder should exist");

        // Analyze
        var analysis = await _injectionService.AnalyzeGameAsync(exePath, RetroTool.DgVoodoo);
        Assert.Equal(ProcessorArchitecture.X64, analysis.Bitness);

        // Inject
        var settings = new DgVoodooSettings
        {
            OutputAPI = "Direct3D 11",
            VideoCard = "GeForce4 MX",
            Resolution = "1920x1080",
            Filtering = "Bilinear",
            Antialiasing = "Off",
            ScalingMode = "Stretched",
            Brightness = 0,
            FpsLimit = 60
        };

        var injectResult = await _injectionService.InjectAsync(
            exePath,
            RetroTool.DgVoodoo,
            "v2.82",
            settings,
            ConflictResolution.BackupAndReplace,
            manualD3DSelection: "D3D9");

        Assert.True(injectResult.Success, $"Injection should succeed: {injectResult.ErrorMessage}");
        Assert.True(File.Exists(Path.Combine(_gameFolder, "D3D9.dll")), "D3D9.dll should be copied");

        // Verify config
        Assert.NotNull(injectResult.ConfigPath);
        var configContent = File.ReadAllText(injectResult.ConfigPath);
        Assert.Contains("[DirectX]", configContent);
        Assert.Contains("dgVoodooWatermark = false", configContent);
        Assert.Contains("FPSLimit = 60", configContent);

        // Remove
        await _injectionService.RemoveAsync(exePath, CleanupScope.DllsAndConfig);
        Assert.False(File.Exists(Path.Combine(_gameFolder, "D3D9.dll")), "D3D9.dll should be deleted");
    }

    /// <summary>
    /// Tests backup and restore functionality during injection and removal.
    /// </summary>
    [Fact]
    public async Task FullWorkflow_BackupAndRestore()
    {
        // Setup mock PE file
        var peBytes = TestPeBuilder.CreateMinimalPe(0x8664, []);
        var exePath = Path.Combine(_gameFolder, "game.exe");
        File.WriteAllBytes(exePath, peBytes);

        // Create existing DLL that should be backed up
        var originalContent = "ORIGINAL_GAME_DLL_CONTENT";
        File.WriteAllText(Path.Combine(_gameFolder, "d3d9.dll"), originalContent);

        // Setup mock download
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
                    }
                ]
            }
        ]
        """;
        SetupMockResponse("https://api.github.com/repos/doitsujin/dxvk/releases", apiResponse);
        var tarGzBytes = CreateMockDxvkTarGz("dxvk-2.4");
        SetupMockDownloadResponse("https://github.com/doitsujin/dxvk/releases/download/v2.4/dxvk-2.4.tar.gz", tarGzBytes);

        // Download
        var versions = await _toolService.GetAvailableVersionsAsync(RetroTool.Dxvk);
        await _toolService.DownloadVersionAsync(versions[0]);

        // Inject with backup
        var settings = new DxvkSettings
        {
            MaxFrameRate = 0,
            EnableHDR = false,
            SyncInterval = -1,
            SamplerAnisotropy = -1
        };

        var injectResult = await _injectionService.InjectAsync(
            exePath,
            RetroTool.Dxvk,
            "v2.4",
            settings,
            ConflictResolution.BackupAndReplace,
            manualD3DSelection: "D3D9");

        Assert.True(injectResult.Success, $"Injection should succeed: {injectResult.ErrorMessage}");
        Assert.Contains("d3d9.dll", injectResult.BackupDlls);

        // Verify backup created
        Assert.True(File.Exists(Path.Combine(_gameFolder, "d3d9.dll.bak")), "Backup should exist");
        Assert.Equal(originalContent, File.ReadAllText(Path.Combine(_gameFolder, "d3d9.dll.bak")));

        // Verify injected DLL is different from original
        Assert.NotEqual(originalContent, File.ReadAllText(Path.Combine(_gameFolder, "d3d9.dll")));

        // Remove - should restore backup
        await _injectionService.RemoveAsync(exePath, CleanupScope.DllsOnly);

        // Verify original restored
        Assert.True(File.Exists(Path.Combine(_gameFolder, "d3d9.dll")), "Original DLL should be restored");
        Assert.Equal(originalContent, File.ReadAllText(Path.Combine(_gameFolder, "d3d9.dll")));
        Assert.False(File.Exists(Path.Combine(_gameFolder, "d3d9.dll.bak")), "Backup should be removed after restore");
    }

    /// <summary>
    /// Tests that re-injection skips backup of tool DLLs.
    /// </summary>
    [Fact]
    public async Task FullWorkflow_ReinjectionSkipsBackup()
    {
        // Setup
        var peBytes = TestPeBuilder.CreateMinimalPe(0x8664, []);
        var exePath = Path.Combine(_gameFolder, "game.exe");
        File.WriteAllBytes(exePath, peBytes);

        // Setup mock download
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
                    }
                ]
            }
        ]
        """;
        SetupMockResponse("https://api.github.com/repos/doitsujin/dxvk/releases", apiResponse);
        var tarGzBytes = CreateMockDxvkTarGz("dxvk-2.4");
        SetupMockDownloadResponse("https://github.com/doitsujin/dxvk/releases/download/v2.4/dxvk-2.4.tar.gz", tarGzBytes);

        var versions = await _toolService.GetAvailableVersionsAsync(RetroTool.Dxvk);
        await _toolService.DownloadVersionAsync(versions[0]);

        var settings = new DxvkSettings
        {
            MaxFrameRate = 0,
            EnableHDR = false,
            SyncInterval = -1,
            SamplerAnisotropy = -1
        };

        // First injection
        var result1 = await _injectionService.InjectAsync(
            exePath,
            RetroTool.Dxvk,
            "v2.4",
            settings,
            ConflictResolution.BackupAndReplace,
            manualD3DSelection: "D3D9");
        Assert.True(result1.Success);

        // Modify injected DLL
        File.WriteAllText(Path.Combine(_gameFolder, "d3d9.dll"), "MODIFIED_TOOL_DLL");

        // Re-injection
        var result2 = await _injectionService.InjectAsync(
            exePath,
            RetroTool.Dxvk,
            "v2.4",
            settings,
            ConflictResolution.BackupAndReplace,
            manualD3DSelection: "D3D9");

        Assert.True(result2.Success);
        // Should NOT have created a backup of the tool DLL
        Assert.Empty(result2.BackupDlls);
        // DLL should be overwritten with fresh tool DLL
        Assert.NotEqual("MODIFIED_TOOL_DLL", File.ReadAllText(Path.Combine(_gameFolder, "d3d9.dll")));
    }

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
    /// Creates a mock DXVK tar.gz with proper structure.
    /// Structure: {topFolder}/x32/d3d9.dll, {topFolder}/x64/d3d9.dll, etc.
    /// </summary>
    private static byte[] CreateMockDxvkTarGz(string topFolder)
    {
        using var ms = new MemoryStream();
        using (var gzip = new GZipStream(ms, CompressionMode.Compress, leaveOpen: true))
        {
            // Write tar entries for DXVK DLLs
            WriteTarEntry(gzip, $"{topFolder}/x32/d3d9.dll", "DXVK_D3D9_X32");
            WriteTarEntry(gzip, $"{topFolder}/x32/d3d10.dll", "DXVK_D3D10_X32");
            WriteTarEntry(gzip, $"{topFolder}/x32/d3d10_1.dll", "DXVK_D3D10_1_X32");
            WriteTarEntry(gzip, $"{topFolder}/x32/d3d11.dll", "DXVK_D3D11_X32");
            WriteTarEntry(gzip, $"{topFolder}/x32/dxgi.dll", "DXVK_DXGI_X32");
            WriteTarEntry(gzip, $"{topFolder}/x64/d3d9.dll", "DXVK_D3D9_X64");
            WriteTarEntry(gzip, $"{topFolder}/x64/d3d10.dll", "DXVK_D3D10_X64");
            WriteTarEntry(gzip, $"{topFolder}/x64/d3d10_1.dll", "DXVK_D3D10_1_X64");
            WriteTarEntry(gzip, $"{topFolder}/x64/d3d11.dll", "DXVK_D3D11_X64");
            WriteTarEntry(gzip, $"{topFolder}/x64/dxgi.dll", "DXVK_DXGI_X64");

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
    /// Creates a mock dgVoodoo2 zip with proper structure.
    /// Structure: dgVoodoo2_82/MS/x86/*.dll, dgVoodoo2_82/MS/x64/*.dll
    /// </summary>
    private static byte[] CreateMockDgVoodooZip()
    {
        using var ms = new MemoryStream();
        using (var archive = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            // Add files with top-level folder that should be stripped
            AddZipEntry(archive, "dgVoodoo2_82/MS/x86/D3D8.dll", "DGVOODOO_D3D8_X86");
            AddZipEntry(archive, "dgVoodoo2_82/MS/x86/D3D9.dll", "DGVOODOO_D3D9_X86");
            AddZipEntry(archive, "dgVoodoo2_82/MS/x86/DDraw.dll", "DGVOODOO_DDRAW_X86");
            AddZipEntry(archive, "dgVoodoo2_82/MS/x86/D3DImm.dll", "DGVOODOO_D3DIMM_X86");
            AddZipEntry(archive, "dgVoodoo2_82/MS/x64/D3D8.dll", "DGVOODOO_D3D8_X64");
            AddZipEntry(archive, "dgVoodoo2_82/MS/x64/D3D9.dll", "DGVOODOO_D3D9_X64");
            AddZipEntry(archive, "dgVoodoo2_82/MS/x64/DDraw.dll", "DGVOODOO_DDRAW_X64");
            AddZipEntry(archive, "dgVoodoo2_82/MS/x64/D3DImm.dll", "DGVOODOO_D3DIMM_X64");
        }
        return ms.ToArray();
    }

    private static void AddZipEntry(ZipArchive archive, string entryName, string content)
    {
        var entry = archive.CreateEntry(entryName);
        using var writer = new StreamWriter(entry.Open());
        writer.Write(content);
    }

    #endregion
}
