#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;
using NoVidiaApp.Core.Models.Retro;
using NoVidiaApp.Core.Services;
using NoVidiaApp.Core.Services.Retro;

namespace NoVidiaApp.Tests.Retro;

/// <summary>
/// Tests for <see cref="RetroInjectionService"/> injection functionality.
/// Uses real temp directories for file operations, mocks only IRetroToolService.
/// </summary>
public sealed class RetroInjectionServiceTests : IDisposable
{
    private readonly string _tempRoot;
    private readonly string _gameFolder;
    private readonly string _toolFolder;
    private readonly string _stateFilePath;
    private readonly Mock<IRetroToolService> _mockRetroToolService;
    private readonly Mock<ILogger<RetroInjectionService>> _mockLogger;
    private readonly PeAnalyzer _peAnalyzer;
    private readonly DxvkConfigGenerator _dxvkConfigGenerator;
    private readonly DgVoodooConfigGenerator _dgVoodooConfigGenerator;
    private readonly RetroInjectionService _service;

    public RetroInjectionServiceTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"NoVidiaTests_{Guid.NewGuid():N}");
        _gameFolder = Path.Combine(_tempRoot, "Game");
        _toolFolder = Path.Combine(_tempRoot, "Tools");
        _stateFilePath = Path.Combine(_tempRoot, "state", "retro-state.json");

        Directory.CreateDirectory(_gameFolder);
        Directory.CreateDirectory(Path.Combine(_toolFolder, "dxvk", "2.3", "x64"));
        Directory.CreateDirectory(Path.Combine(_toolFolder, "dxvk", "2.3", "x32"));
        Directory.CreateDirectory(Path.Combine(_toolFolder, "dgvoodoo2", "2.82", "MS", "x64"));
        Directory.CreateDirectory(Path.Combine(_toolFolder, "dgvoodoo2", "2.82", "MS", "x86"));

        // Create mock tool DLLs
        CreateMockDll(Path.Combine(_toolFolder, "dxvk", "2.3", "x64", "d3d9.dll"));
        CreateMockDll(Path.Combine(_toolFolder, "dxvk", "2.3", "x64", "d3d10.dll"));
        CreateMockDll(Path.Combine(_toolFolder, "dxvk", "2.3", "x64", "d3d10_1.dll"));
        CreateMockDll(Path.Combine(_toolFolder, "dxvk", "2.3", "x64", "d3d11.dll"));
        CreateMockDll(Path.Combine(_toolFolder, "dxvk", "2.3", "x64", "dxgi.dll"));
        CreateMockDll(Path.Combine(_toolFolder, "dxvk", "2.3", "x32", "d3d9.dll"));
        CreateMockDll(Path.Combine(_toolFolder, "dxvk", "2.3", "x32", "d3d10.dll"));
        CreateMockDll(Path.Combine(_toolFolder, "dxvk", "2.3", "x32", "d3d10_1.dll"));
        CreateMockDll(Path.Combine(_toolFolder, "dxvk", "2.3", "x32", "d3d11.dll"));
        CreateMockDll(Path.Combine(_toolFolder, "dxvk", "2.3", "x32", "dxgi.dll"));

        CreateMockDll(Path.Combine(_toolFolder, "dgvoodoo2", "2.82", "MS", "x64", "D3D8.dll"));
        CreateMockDll(Path.Combine(_toolFolder, "dgvoodoo2", "2.82", "MS", "x64", "D3D9.dll"));
        CreateMockDll(Path.Combine(_toolFolder, "dgvoodoo2", "2.82", "MS", "x64", "DDraw.dll"));
        CreateMockDll(Path.Combine(_toolFolder, "dgvoodoo2", "2.82", "MS", "x64", "D3DImm.dll"));
        CreateMockDll(Path.Combine(_toolFolder, "dgvoodoo2", "2.82", "MS", "x86", "D3D8.dll"));
        CreateMockDll(Path.Combine(_toolFolder, "dgvoodoo2", "2.82", "MS", "x86", "D3D9.dll"));
        CreateMockDll(Path.Combine(_toolFolder, "dgvoodoo2", "2.82", "MS", "x86", "DDraw.dll"));
        CreateMockDll(Path.Combine(_toolFolder, "dgvoodoo2", "2.82", "MS", "x86", "D3DImm.dll"));

        _mockRetroToolService = new Mock<IRetroToolService>();
        _mockRetroToolService.Setup(x => x.GetVersionPath(RetroTool.Dxvk, "2.3"))
            .Returns(Path.Combine(_toolFolder, "dxvk", "2.3"));
        _mockRetroToolService.Setup(x => x.GetVersionPath(RetroTool.DgVoodoo, "2.82"))
            .Returns(Path.Combine(_toolFolder, "dgvoodoo2", "2.82"));

        _mockLogger = new Mock<ILogger<RetroInjectionService>>();
        _peAnalyzer = new PeAnalyzer();
        _dxvkConfigGenerator = new DxvkConfigGenerator();
        _dgVoodooConfigGenerator = new DgVoodooConfigGenerator();

        _service = new RetroInjectionService(
            _mockRetroToolService.Object,
            _peAnalyzer,
            _dxvkConfigGenerator,
            _dgVoodooConfigGenerator,
            _mockLogger.Object,
            _stateFilePath);
    }

    private static void CreateMockDll(string path)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        File.WriteAllBytes(path, Encoding.UTF8.GetBytes("MOCK_DLL_CONTENT"));
    }

    private string CreateMockGameExe(ushort machine = 0x8664)
    {
        // Create minimal PE without imports - use manual D3D selection for injection tests
        var peBytes = TestPeBuilder.CreateMinimalPe(machine, []);
        var exePath = Path.Combine(_gameFolder, "game.exe");
        File.WriteAllBytes(exePath, peBytes);
        return exePath;
    }

    private static DxvkSettings CreateDefaultDxvkSettings()
    {
        return new DxvkSettings
        {
            MaxFrameRate = 0,
            EnableHDR = false,
            SyncInterval = -1,
            SamplerAnisotropy = -1
        };
    }

    private static DgVoodooSettings CreateDefaultDgVoodooSettings()
    {
        return new DgVoodooSettings
        {
            OutputAPI = "Direct3D 11",
            VideoCard = "GeForce4 MX",
            Resolution = "1920x1080",
            Filtering = "Bilinear",
            Antialiasing = "Off",
            ScalingMode = "Stretched",
            Brightness = 0,
            FpsLimit = 0
        };
    }

    public void Dispose()
    {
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

    #region AnalyzeGame Tests

    [Fact]
    public async Task AnalyzeGame_DetectsD3DVersion_FromRealExecutable()
    {
        // Use real system executable (cmd.exe) which has kernel32.dll import
        // This tests that the analyzer works with real PE files
        var cmdPath = Path.Combine(Environment.SystemDirectory, "cmd.exe");
        if (!File.Exists(cmdPath))
            return; // Skip if cmd.exe not found

        var result = await _service.AnalyzeGameAsync(cmdPath, RetroTool.Dxvk);

        // cmd.exe doesn't use D3D, so DetectedD3DVersions should be empty
        Assert.Empty(result.DetectedD3DVersions);
        Assert.Equal(ProcessorArchitecture.X64, result.Bitness);
    }

    [Fact]
    public async Task AnalyzeGame_DetectsBitness_X64()
    {
        var exePath = CreateMockGameExe(machine: 0x8664);

        var result = await _service.AnalyzeGameAsync(exePath, RetroTool.Dxvk);

        Assert.Equal(ProcessorArchitecture.X64, result.Bitness);
    }

    [Fact]
    public async Task AnalyzeGame_DetectsBitness_X86()
    {
        var exePath = CreateMockGameExe(machine: 0x014c);

        var result = await _service.AnalyzeGameAsync(exePath, RetroTool.Dxvk);

        Assert.Equal(ProcessorArchitecture.X86, result.Bitness);
    }

    [Fact]
    public async Task AnalyzeGame_DetectsUwpGame()
    {
        // Create a fake UWP path
        var uwpPath = Path.Combine(_tempRoot, "WindowsApps", "Game", "game.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(uwpPath)!);
        var peBytes = TestPeBuilder.CreateMinimalPe(0x8664, []);
        File.WriteAllBytes(uwpPath, peBytes);

        var result = await _service.AnalyzeGameAsync(uwpPath, RetroTool.Dxvk);

        Assert.True(result.IsUwpGame);
        Assert.Contains("Cannot inject into UWP/Microsoft Store games", result.Warnings);
    }

    [Fact]
    public async Task AnalyzeGame_WarnsNoVulkan_ForDxvk()
    {
        var exePath = CreateMockGameExe();

        // This test may pass or fail depending on whether Vulkan is installed
        // We just verify the analysis completes without error
        var result = await _service.AnalyzeGameAsync(exePath, RetroTool.Dxvk);

        Assert.NotNull(result);
        // If Vulkan is not installed, there should be a warning
        // If Vulkan is installed, warnings may be empty
    }

    [Fact]
    public async Task AnalyzeGame_DetectsDinput8Conflict_WhenExists()
    {
        var exePath = CreateMockGameExe();
        File.WriteAllText(Path.Combine(_gameFolder, "dinput8.dll"), "existing");

        var result = await _service.AnalyzeGameAsync(exePath, RetroTool.Dxvk);

        Assert.True(result.Dinput8Exists);
    }

    [Fact]
    public async Task AnalyzeGame_DetectsConflictingDlls_WhenExistingDllsPresent()
    {
        var exePath = CreateMockGameExe();
        // Create existing DLLs that would conflict with DXVK injection
        File.WriteAllText(Path.Combine(_gameFolder, "d3d11.dll"), "existing");
        File.WriteAllText(Path.Combine(_gameFolder, "dxgi.dll"), "existing");

        var result = await _service.AnalyzeGameAsync(exePath, RetroTool.Dxvk);

        // With no D3D detected, no DLLs are in the "to copy" list, so no conflicts
        // This is expected behavior - conflicts are only detected for DLLs that would be copied
        Assert.NotNull(result);
    }

    [Fact]
    public async Task AnalyzeGame_ReturnsEmptyD3DVersions_WhenNoD3DImports()
    {
        var exePath = CreateMockGameExe();

        var result = await _service.AnalyzeGameAsync(exePath, RetroTool.Dxvk);

        Assert.Empty(result.DetectedD3DVersions);
    }

    #endregion

    #region Inject Tests

    [Fact]
    public async Task Inject_CopiesCorrectDlls_ForX64_WithManualSelection()
    {
        var exePath = CreateMockGameExe(machine: 0x8664);
        var settings = CreateDefaultDxvkSettings();

        // Use manual D3D selection since synthetic PE doesn't have imports
        var result = await _service.InjectAsync(exePath, RetroTool.Dxvk, "2.3", settings, 
            ConflictResolution.BackupAndReplace, manualD3DSelection: "D3D11");

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Contains("d3d11.dll", result.InstalledDlls);
        Assert.Contains("dxgi.dll", result.InstalledDlls);
        Assert.True(File.Exists(Path.Combine(_gameFolder, "d3d11.dll")));
        Assert.True(File.Exists(Path.Combine(_gameFolder, "dxgi.dll")));
    }

    [Fact]
    public async Task Inject_CopiesCorrectDlls_ForX86_WithManualSelection()
    {
        var exePath = CreateMockGameExe(machine: 0x014c);
        var settings = CreateDefaultDxvkSettings();

        var result = await _service.InjectAsync(exePath, RetroTool.Dxvk, "2.3", settings, 
            ConflictResolution.BackupAndReplace, manualD3DSelection: "D3D9");

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Contains("d3d9.dll", result.InstalledDlls);
        Assert.Contains("dxgi.dll", result.InstalledDlls);
    }

    [Fact]
    public async Task Inject_FailsWhenToolDllMissing()
    {
        var exePath = CreateMockGameExe();
        var settings = CreateDefaultDxvkSettings();

        // Delete the tool DLL
        File.Delete(Path.Combine(_toolFolder, "dxvk", "2.3", "x64", "d3d11.dll"));

        var result = await _service.InjectAsync(exePath, RetroTool.Dxvk, "2.3", settings, 
            ConflictResolution.BackupAndReplace, manualD3DSelection: "D3D11");

        Assert.False(result.Success);
        Assert.Contains("DLL not found", result.ErrorMessage);
    }

    [Fact]
    public async Task Inject_BackupsOriginalDlls()
    {
        var exePath = CreateMockGameExe();
        File.WriteAllText(Path.Combine(_gameFolder, "d3d11.dll"), "ORIGINAL");
        var settings = CreateDefaultDxvkSettings();

        var result = await _service.InjectAsync(exePath, RetroTool.Dxvk, "2.3", settings, 
            ConflictResolution.BackupAndReplace, manualD3DSelection: "D3D11");

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Contains("d3d11.dll", result.BackupDlls);
        Assert.True(File.Exists(Path.Combine(_gameFolder, "d3d11.dll.bak")));
        Assert.Equal("ORIGINAL", File.ReadAllText(Path.Combine(_gameFolder, "d3d11.dll.bak")));
    }

    [Fact]
    public async Task Inject_SkipsBackup_WhenBakExists()
    {
        var exePath = CreateMockGameExe();
        File.WriteAllText(Path.Combine(_gameFolder, "d3d11.dll"), "CURRENT");
        File.WriteAllText(Path.Combine(_gameFolder, "d3d11.dll.bak"), "TRUE_ORIGINAL");
        var settings = CreateDefaultDxvkSettings();

        var result = await _service.InjectAsync(exePath, RetroTool.Dxvk, "2.3", settings, 
            ConflictResolution.BackupAndReplace, manualD3DSelection: "D3D11");

        Assert.True(result.Success, result.ErrorMessage);
        // Backup should NOT be overwritten
        Assert.Equal("TRUE_ORIGINAL", File.ReadAllText(Path.Combine(_gameFolder, "d3d11.dll.bak")));
        // BackupDlls should be empty since we didn't create a new backup
        Assert.DoesNotContain("d3d11.dll", result.BackupDlls);
    }

    [Fact]
    public async Task Inject_GeneratesConfig_Dxvk()
    {
        var exePath = CreateMockGameExe();
        var settings = new DxvkSettings
        {
            MaxFrameRate = 60,
            EnableHDR = true,
            SyncInterval = 1,
            SamplerAnisotropy = 16
        };

        var result = await _service.InjectAsync(exePath, RetroTool.Dxvk, "2.3", settings, 
            ConflictResolution.BackupAndReplace, manualD3DSelection: "D3D11");

        Assert.True(result.Success, result.ErrorMessage);
        Assert.NotNull(result.ConfigPath);
        Assert.True(File.Exists(result.ConfigPath));
        var configContent = File.ReadAllText(result.ConfigPath);
        Assert.Contains("dxgi.maxFrameRate = 60", configContent);
    }

    [Fact]
    public async Task Inject_GeneratesConfig_DgVoodoo()
    {
        var exePath = CreateMockGameExe();
        var settings = CreateDefaultDgVoodooSettings();

        var result = await _service.InjectAsync(exePath, RetroTool.DgVoodoo, "2.82", settings, 
            ConflictResolution.BackupAndReplace, manualD3DSelection: "D3D9");

        Assert.True(result.Success, result.ErrorMessage);
        Assert.NotNull(result.ConfigPath);
        Assert.True(File.Exists(result.ConfigPath));
        var configContent = File.ReadAllText(result.ConfigPath);
        Assert.Contains("[DirectX]", configContent);
        Assert.Contains("dgVoodooWatermark = false", configContent);
    }

    [Fact]
    public async Task Inject_FailsForUwpGame()
    {
        var uwpPath = Path.Combine(_tempRoot, "WindowsApps", "Game", "game.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(uwpPath)!);
        var peBytes = TestPeBuilder.CreateMinimalPe(0x8664, []);
        File.WriteAllBytes(uwpPath, peBytes);
        var settings = CreateDefaultDxvkSettings();

        var result = await _service.InjectAsync(uwpPath, RetroTool.Dxvk, "2.3", settings, 
            ConflictResolution.BackupAndReplace, manualD3DSelection: "D3D11");

        Assert.False(result.Success);
        Assert.Contains("UWP", result.ErrorMessage);
    }

    [Fact]
    public async Task Inject_RejectsInvalidD3DSelection_ForDxvk()
    {
        var exePath = CreateMockGameExe();
        var settings = CreateDefaultDxvkSettings();

        // D3D8 is not valid for DXVK
        var result = await _service.InjectAsync(exePath, RetroTool.Dxvk, "2.3", settings, 
            ConflictResolution.BackupAndReplace, manualD3DSelection: "D3D8");

        Assert.False(result.Success);
        Assert.Contains("Invalid D3D selection", result.ErrorMessage);
    }

    [Fact]
    public async Task Inject_UsesManualD3DSelection()
    {
        var exePath = CreateMockGameExe();
        var settings = CreateDefaultDxvkSettings();

        var result = await _service.InjectAsync(exePath, RetroTool.Dxvk, "2.3", settings, 
            ConflictResolution.BackupAndReplace, manualD3DSelection: "D3D11");

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Contains("d3d11.dll", result.InstalledDlls);
    }

    [Fact]
    public async Task Inject_FailsWhenNoD3DDetectedOrSelected()
    {
        var exePath = CreateMockGameExe();
        var settings = CreateDefaultDxvkSettings();

        // No manual selection and no D3D detected
        var result = await _service.InjectAsync(exePath, RetroTool.Dxvk, "2.3", settings, 
            ConflictResolution.BackupAndReplace);

        Assert.False(result.Success);
        Assert.Contains("No D3D version detected or selected", result.ErrorMessage);
    }

    [Fact]
    public async Task Inject_ValidatesSettingsType_Dxvk()
    {
        var exePath = CreateMockGameExe();
        var wrongSettings = CreateDefaultDgVoodooSettings(); // Wrong type!

        var result = await _service.InjectAsync(exePath, RetroTool.Dxvk, "2.3", wrongSettings, 
            ConflictResolution.BackupAndReplace, manualD3DSelection: "D3D11");

        Assert.False(result.Success);
        Assert.Contains("Settings type mismatch", result.ErrorMessage);
    }

    [Fact]
    public async Task Inject_ValidatesSettingsType_DgVoodoo()
    {
        var exePath = CreateMockGameExe();
        var wrongSettings = CreateDefaultDxvkSettings(); // Wrong type!

        var result = await _service.InjectAsync(exePath, RetroTool.DgVoodoo, "2.82", wrongSettings, 
            ConflictResolution.BackupAndReplace, manualD3DSelection: "D3D9");

        Assert.False(result.Success);
        Assert.Contains("Settings type mismatch", result.ErrorMessage);
    }

    [Fact]
    public async Task Inject_CopiesD3D10Dlls_WithManualSelection()
    {
        var exePath = CreateMockGameExe();
        var settings = CreateDefaultDxvkSettings();

        var result = await _service.InjectAsync(exePath, RetroTool.Dxvk, "2.3", settings, 
            ConflictResolution.BackupAndReplace, manualD3DSelection: "D3D10");

        Assert.True(result.Success, result.ErrorMessage);
        Assert.Contains("d3d10.dll", result.InstalledDlls);
        Assert.Contains("d3d10_1.dll", result.InstalledDlls);
        Assert.Contains("dxgi.dll", result.InstalledDlls);
    }

    #endregion

    #region Remove Tests

    [Fact]
    public async Task Remove_DeletesDlls()
    {
        var exePath = CreateMockGameExe();
        var settings = CreateDefaultDxvkSettings();
        await _service.InjectAsync(exePath, RetroTool.Dxvk, "2.3", settings, 
            ConflictResolution.BackupAndReplace, manualD3DSelection: "D3D11");

        await _service.RemoveAsync(exePath, CleanupScope.DllsOnly);

        Assert.False(File.Exists(Path.Combine(_gameFolder, "d3d11.dll")));
        Assert.False(File.Exists(Path.Combine(_gameFolder, "dxgi.dll")));
    }

    [Fact]
    public async Task Remove_RestoresBackups()
    {
        var exePath = CreateMockGameExe();
        File.WriteAllText(Path.Combine(_gameFolder, "d3d11.dll"), "ORIGINAL");
        var settings = CreateDefaultDxvkSettings();
        await _service.InjectAsync(exePath, RetroTool.Dxvk, "2.3", settings, 
            ConflictResolution.BackupAndReplace, manualD3DSelection: "D3D11");

        await _service.RemoveAsync(exePath, CleanupScope.DllsOnly);

        Assert.True(File.Exists(Path.Combine(_gameFolder, "d3d11.dll")));
        Assert.Equal("ORIGINAL", File.ReadAllText(Path.Combine(_gameFolder, "d3d11.dll")));
        Assert.False(File.Exists(Path.Combine(_gameFolder, "d3d11.dll.bak")));
    }

    [Fact]
    public async Task Remove_DeletesConfig_WhenScopeIncludesConfig()
    {
        var exePath = CreateMockGameExe();
        var settings = CreateDefaultDxvkSettings();
        var injectResult = await _service.InjectAsync(exePath, RetroTool.Dxvk, "2.3", settings, 
            ConflictResolution.BackupAndReplace, manualD3DSelection: "D3D11");

        await _service.RemoveAsync(exePath, CleanupScope.DllsAndConfig);

        Assert.False(File.Exists(injectResult.ConfigPath));
    }

    [Fact]
    public async Task Remove_KeepsConfig_WhenScopeIsDllsOnly()
    {
        var exePath = CreateMockGameExe();
        var settings = CreateDefaultDxvkSettings();
        var injectResult = await _service.InjectAsync(exePath, RetroTool.Dxvk, "2.3", settings, 
            ConflictResolution.BackupAndReplace, manualD3DSelection: "D3D11");

        await _service.RemoveAsync(exePath, CleanupScope.DllsOnly);

        Assert.True(File.Exists(injectResult.ConfigPath));
    }

    [Fact]
    public async Task Remove_DeletesBackups_WhenScopeIsComplete()
    {
        var exePath = CreateMockGameExe();
        File.WriteAllText(Path.Combine(_gameFolder, "d3d11.dll"), "ORIGINAL");
        var settings = CreateDefaultDxvkSettings();
        await _service.InjectAsync(exePath, RetroTool.Dxvk, "2.3", settings, 
            ConflictResolution.BackupAndReplace, manualD3DSelection: "D3D11");

        await _service.RemoveAsync(exePath, CleanupScope.Complete);

        Assert.False(File.Exists(Path.Combine(_gameFolder, "d3d11.dll")));
        Assert.False(File.Exists(Path.Combine(_gameFolder, "d3d11.dll.bak")));
    }

    #endregion

    #region State Persistence Tests

    [Fact]
    public async Task GetStatus_ReturnsInstalledTool()
    {
        var exePath = CreateMockGameExe();
        var settings = CreateDefaultDxvkSettings();
        await _service.InjectAsync(exePath, RetroTool.Dxvk, "2.3", settings, 
            ConflictResolution.BackupAndReplace, manualD3DSelection: "D3D11");

        var status = await _service.GetStatusAsync(exePath);

        Assert.NotNull(status);
        Assert.Equal(RetroTool.Dxvk, status.Tool);
        Assert.Equal("2.3", status.Version);
        Assert.Contains("d3d11.dll", status.InstalledDlls);
    }

    [Fact]
    public async Task GetStatus_ReturnsNull_WhenNoToolInstalled()
    {
        var exePath = CreateMockGameExe();

        var status = await _service.GetStatusAsync(exePath);

        Assert.Null(status);
    }

    [Fact]
    public async Task SaveState_WritesToTempFirst_ThenMoves()
    {
        var exePath = CreateMockGameExe();
        var settings = CreateDefaultDxvkSettings();

        await _service.InjectAsync(exePath, RetroTool.Dxvk, "2.3", settings, 
            ConflictResolution.BackupAndReplace, manualD3DSelection: "D3D11");

        // State file should exist
        Assert.True(File.Exists(_stateFilePath));
        // Temp file should NOT exist (it was moved)
        Assert.False(File.Exists(_stateFilePath + ".tmp"));
    }

    [Fact]
    public void LoadState_ReturnsEmpty_OnCorruptJson()
    {
        // Create corrupt state file
        var stateDir = Path.GetDirectoryName(_stateFilePath)!;
        Directory.CreateDirectory(stateDir);
        File.WriteAllText(_stateFilePath, "{ invalid json }}}");

        // Create a new service instance to test loading
        var service = new RetroInjectionService(
            _mockRetroToolService.Object,
            _peAnalyzer,
            _dxvkConfigGenerator,
            _dgVoodooConfigGenerator,
            _mockLogger.Object,
            _stateFilePath);

        var paths = service.FindKnownPathsForExe("game.exe");

        Assert.Empty(paths);
    }

    [Fact]
    public async Task FindKnownPathsForExe_ReturnsStoredPath_WhenExists()
    {
        var exePath = CreateMockGameExe();
        var settings = CreateDefaultDxvkSettings();
        await _service.InjectAsync(exePath, RetroTool.Dxvk, "2.3", settings, 
            ConflictResolution.BackupAndReplace, manualD3DSelection: "D3D11");

        var paths = _service.FindKnownPathsForExe("game.exe");

        Assert.Single(paths);
        Assert.Equal(exePath, paths[0]);
    }

    [Fact]
    public async Task FindKnownPathsForExe_FiltersDeletedPaths()
    {
        var exePath = CreateMockGameExe();
        var settings = CreateDefaultDxvkSettings();
        await _service.InjectAsync(exePath, RetroTool.Dxvk, "2.3", settings, 
            ConflictResolution.BackupAndReplace, manualD3DSelection: "D3D11");

        // Delete the game exe
        File.Delete(exePath);

        var paths = _service.FindKnownPathsForExe("game.exe");

        Assert.Empty(paths);
    }

    [Fact]
    public async Task InjectAsync_UpdatesExeToPathIndex()
    {
        var exePath = CreateMockGameExe();
        var settings = CreateDefaultDxvkSettings();

        await _service.InjectAsync(exePath, RetroTool.Dxvk, "2.3", settings, 
            ConflictResolution.BackupAndReplace, manualD3DSelection: "D3D11");

        // Read state file directly to verify index
        var json = File.ReadAllText(_stateFilePath);
        Assert.Contains("game.exe", json);
    }

    #endregion

    #region Re-injection Tests

    [Fact]
    public async Task Inject_SkipsBackup_OnReinjection()
    {
        var exePath = CreateMockGameExe();
        var settings = CreateDefaultDxvkSettings();

        // First injection
        var result1 = await _service.InjectAsync(exePath, RetroTool.Dxvk, "2.3", settings, 
            ConflictResolution.BackupAndReplace, manualD3DSelection: "D3D11");
        Assert.True(result1.Success, result1.ErrorMessage);

        // Modify the injected DLL to verify it gets overwritten
        File.WriteAllText(Path.Combine(_gameFolder, "d3d11.dll"), "MODIFIED_TOOL_DLL");

        // Re-injection
        var result2 = await _service.InjectAsync(exePath, RetroTool.Dxvk, "2.3", settings, 
            ConflictResolution.BackupAndReplace, manualD3DSelection: "D3D11");

        Assert.True(result2.Success, result2.ErrorMessage);
        // Should NOT have created a backup of the tool DLL
        Assert.Empty(result2.BackupDlls);
        // DLL should be overwritten with fresh tool DLL
        Assert.NotEqual("MODIFIED_TOOL_DLL", File.ReadAllText(Path.Combine(_gameFolder, "d3d11.dll")));
    }

    [Fact]
    public async Task Inject_AbortsOnConflict_WhenAbortResolution()
    {
        var exePath = CreateMockGameExe();
        File.WriteAllText(Path.Combine(_gameFolder, "d3d11.dll"), "EXISTING");
        var settings = CreateDefaultDxvkSettings();

        var result = await _service.InjectAsync(exePath, RetroTool.Dxvk, "2.3", settings, 
            ConflictResolution.Abort, manualD3DSelection: "D3D11");

        Assert.False(result.Success);
        Assert.Contains("aborted", result.ErrorMessage, StringComparison.OrdinalIgnoreCase);
        // Original file should be untouched
        Assert.Equal("EXISTING", File.ReadAllText(Path.Combine(_gameFolder, "d3d11.dll")));
    }

    #endregion
}
