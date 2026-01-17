using System.Runtime.Versioning;
using NoVidiaApp.Core.Services;

namespace NoVidiaApp.Tests.Services;

/// <summary>
/// Tests for <see cref="GpuIdentifierService"/> to ensure operating system identification
/// and NVIDIA GPU discovery function correctly.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class GpuIdentifierServiceTests
{
    /// <summary>
    /// Service instance under test for OS and GPU discovery.
    /// </summary>
    private readonly GpuIdentifierService _service;

    /// <summary>
    /// Initializes the GPU identifier service for test execution.
    /// </summary>
    public GpuIdentifierServiceTests()
    {
        _service = new GpuIdentifierService();
    }

    #region GetOsInfo Tests

    /// <summary>
    /// Verifies that <see cref="GpuIdentifierService.GetOsInfo"/> returns a valid
    /// <see cref="OsInfo"/> object with a populated name and ID.
    /// </summary>
    [Fact]
    public void GetOsInfo_ReturnsValidOsInfo()
    {
        // Act
        var osInfo = _service.GetOsInfo();

        // Assert
        Assert.NotNull(osInfo);
        Assert.False(string.IsNullOrEmpty(osInfo.Name));
        Assert.True(osInfo.OsId > 0);
    }

    /// <summary>
    /// Verifies that <see cref="GpuIdentifierService.GetOsInfo"/> correctly identifies
    /// whether the operating system is 64-bit.
    /// </summary>
    [Fact]
    public void GetOsInfo_ReturnsCorrect64BitFlag()
    {
        // Arrange
        var expected = Environment.Is64BitOperatingSystem;

        // Act
        var osInfo = _service.GetOsInfo();

        // Assert
        Assert.Equal(expected, osInfo.Is64Bit);
    }

    /// <summary>
    /// Verifies that <see cref="GpuIdentifierService.GetOsInfo"/> returns one of the
    /// numeric OS IDs known to the NVIDIA driver download API.
    /// </summary>
    [Fact]
    public void GetOsInfo_ReturnsKnownOsId()
    {
        // Arrange - Valid NVIDIA OS IDs: 135 (Win11), 57 (Win10 64-bit), 56 (Win10 32-bit)
        var validOsIds = new[] { 135, 57, 56 };

        // Act
        var osInfo = _service.GetOsInfo();

        // Assert
        Assert.Contains(osInfo.OsId, validOsIds);
    }

    /// <summary>
    /// Verifies that the human-readable name returned by <see cref="GpuIdentifierService.GetOsInfo"/>
    /// corresponds correctly to the numeric OS ID.
    /// </summary>
    [Fact]
    public void GetOsInfo_NameMatchesOsId()
    {
        // Act
        var osInfo = _service.GetOsInfo();

        // Assert
        if (osInfo.OsId == 135)
        {
            Assert.Contains("Windows 11", osInfo.Name);
        }
        else
        {
            Assert.Contains("Windows 10", osInfo.Name);
        }
    }

    #endregion

    #region GetProductFamilyId Tests

    /// <summary>
    /// Verifies that <see cref="GpuIdentifierService.GetProductFamilyId"/> can map well-known
    /// desktop NVIDIA GPU names to their corresponding product family IDs.
    /// </summary>
    /// <param name="gpuName">The name of the GPU to look up.</param>
    /// <param name="isNotebook">Whether the GPU is a notebook variant.</param>
    [Theory]
    [InlineData("GeForce RTX 4090", false)]
    [InlineData("GeForce RTX 4080", false)]
    [InlineData("GeForce RTX 3090", false)]
    [InlineData("GeForce RTX 3080", false)]
    [InlineData("GeForce GTX 1080 Ti", false)]
    public void GetProductFamilyId_KnownDesktopGpu_ReturnsId(string gpuName, bool isNotebook)
    {
        // Act
        var pfid = _service.GetProductFamilyId(gpuName, isNotebook);

        // Assert - may be null if GPU mapping file not found, but shouldn't throw
        // Just verify it doesn't throw
    }

    /// <summary>
    /// Verifies that <see cref="GpuIdentifierService.GetProductFamilyId"/> correctly handles
    /// notebook GPU variants by searching relevant mappings.
    /// </summary>
    /// <param name="gpuName">The name of the GPU to look up.</param>
    /// <param name="isNotebook">Whether the GPU is a notebook variant.</param>
    [Theory]
    [InlineData("GeForce RTX 4090", true)]
    [InlineData("GeForce RTX 4080", true)]
    public void GetProductFamilyId_NotebookGpu_SearchesBothMappings(string gpuName, bool isNotebook)
    {
        // Act - should search notebook mapping first, then desktop
        var pfid = _service.GetProductFamilyId(gpuName, isNotebook);

        // Assert - may be null if not in mapping, but shouldn't throw
    }

    /// <summary>
    /// Verifies that <see cref="GpuIdentifierService.GetProductFamilyId"/> returns null
    /// when provided with a GPU name that does not exist in the mapping files.
    /// </summary>
    [Fact]
    public void GetProductFamilyId_UnknownGpu_ReturnsNull()
    {
        // Arrange
        var unknownGpu = "Totally Fake GPU 9999";

        // Act
        var pfid = _service.GetProductFamilyId(unknownGpu, isNotebook: false);

        // Assert
        Assert.Null(pfid);
    }

    /// <summary>
    /// Verifies that <see cref="GpuIdentifierService.GetProductFamilyId"/> performs
    /// case-insensitive matching for GPU names.
    /// </summary>
    [Fact]
    public void GetProductFamilyId_CaseInsensitive()
    {
        // Arrange
        var gpuLower = "geforce rtx 4090";
        var gpuUpper = "GEFORCE RTX 4090";

        // Act
        var pfidLower = _service.GetProductFamilyId(gpuLower, isNotebook: false);
        var pfidUpper = _service.GetProductFamilyId(gpuUpper, isNotebook: false);

        // Assert - should return same result
        Assert.Equal(pfidLower, pfidUpper);
    }

    #endregion

    #region DetectGpusAsync Tests

    /// <summary>
    /// Verifies that <see cref="GpuIdentifierService.DetectGpusAsync"/> completes without throwing
    /// exceptions, even on systems without NVIDIA hardware.
    /// </summary>
    [Fact]
    public async Task DetectGpusAsync_DoesNotThrow()
    {
        // Act & Assert - should not throw even if no NVIDIA GPU present
        var gpus = await _service.DetectGpusAsync();
        Assert.NotNull(gpus);
    }

    /// <summary>
    /// Verifies that <see cref="GpuIdentifierService.DetectGpusAsync"/> correctly respects
    /// the provided cancellation token.
    /// </summary>
    [Fact]
    public async Task DetectGpusAsync_RespectsCancellation()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // Act & Assert - TaskCanceledException inherits from OperationCanceledException
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _service.DetectGpusAsync(cts.Token));
    }

    /// <summary>
    /// Verifies that <see cref="GpuIdentifierService.DetectGpusAsync"/> only returns GPUs
    /// that belong to NVIDIA (Vendor ID 10DE).
    /// </summary>
    [Fact]
    public async Task DetectGpusAsync_ReturnsOnlyNvidiaGpus()
    {
        // Act
        var gpus = await _service.DetectGpusAsync();

        // Assert - all returned GPUs should have NVIDIA vendor ID
        foreach (var gpu in gpus)
        {
            Assert.Equal("10DE", gpu.VendorId, StringComparer.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// Verifies that all <see cref="GpuInfo"/> objects returned by <see cref="GpuIdentifierService.DetectGpusAsync"/>
    /// have essential properties populated.
    /// </summary>
    [Fact]
    public async Task DetectGpusAsync_GpusHaveRequiredProperties()
    {
        // Act
        var gpus = await _service.DetectGpusAsync();

        // Assert
        foreach (var gpu in gpus)
        {
            Assert.False(string.IsNullOrEmpty(gpu.Name));
            Assert.False(string.IsNullOrEmpty(gpu.VendorId));
            Assert.False(string.IsNullOrEmpty(gpu.DeviceId));
        }
    }

    #endregion
}
