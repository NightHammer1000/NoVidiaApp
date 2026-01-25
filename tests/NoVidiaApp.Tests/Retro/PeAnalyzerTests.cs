#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;
using NoVidiaApp.Core.Models.Retro;
using NoVidiaApp.Core.Services;

namespace NoVidiaApp.Tests.Retro;

/// <summary>
/// Tests for <see cref="PeAnalyzer"/> PE file parsing functionality.
/// Uses real temp files with minimal valid PE structures for testing.
/// </summary>
public sealed class PeAnalyzerTests : IDisposable
{
    private readonly PeAnalyzer _analyzer;
    private readonly List<string> _tempFiles = [];

    public PeAnalyzerTests()
    {
        _analyzer = new PeAnalyzer();
    }

    /// <summary>
    /// Creates a minimal valid PE file with specified machine type and imports.
    /// Returns the path to the temp file.
    /// </summary>
    private string WriteTempPe(ushort machine, string[] imports)
    {
        var peBytes = TestPeBuilder.CreateMinimalPe(machine, imports);
        var tempPath = Path.GetTempFileName();
        File.WriteAllBytes(tempPath, peBytes);
        _tempFiles.Add(tempPath);
        return tempPath;
    }

    [Fact]
    public void GetBitness_ReturnsX64_ForSystemCmd()
    {
        // Use real system executable (cmd.exe is always x64 on 64-bit Windows)
        var cmdPath = Path.Combine(Environment.SystemDirectory, "cmd.exe");
        if (!File.Exists(cmdPath))
            return; // Skip if cmd.exe not found
        
        var result = _analyzer.GetBitness(cmdPath);
        Assert.Equal(ProcessorArchitecture.X64, result);
    }

    [Fact]
    public void GetBitness_ReturnsX86_ForI386Machine()
    {
        var tempPath = WriteTempPe(0x014c, []);
        var result = _analyzer.GetBitness(tempPath);
        Assert.Equal(ProcessorArchitecture.X86, result);
    }

    [Fact]
    public void GetBitness_ReturnsX64_ForAmd64Machine()
    {
        var tempPath = WriteTempPe(0x8664, []);
        var result = _analyzer.GetBitness(tempPath);
        Assert.Equal(ProcessorArchitecture.X64, result);
    }

    [Fact]
    public void GetImportedDlls_ReturnsEmptyList_WhenNoImports()
    {
        var tempPath = WriteTempPe(0x014c, []);
        var result = _analyzer.GetImportedDlls(tempPath);
        Assert.Empty(result);
    }

    [Fact]
    public void DetectD3DVersion_ReturnsEmpty_WhenNoD3DImports()
    {
        var tempPath = WriteTempPe(0x014c, ["kernel32.dll", "user32.dll"]);
        var result = _analyzer.DetectD3DVersion(tempPath);
        Assert.Empty(result);
    }

    [Fact]
    public void GetBitness_ThrowsFileNotFound_ForMissingFile()
    {
        var nonExistentPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Assert.Throws<FileNotFoundException>(() => _analyzer.GetBitness(nonExistentPath));
    }

    [Fact]
    public void GetBitness_ThrowsInvalidData_ForInvalidPE()
    {
        var tempPath = Path.GetTempFileName();
        _tempFiles.Add(tempPath);
        File.WriteAllBytes(tempPath, [0x00, 0x01, 0x02, 0x03]); // Invalid PE
        
        Assert.Throws<InvalidDataException>(() => _analyzer.GetBitness(tempPath));
    }

    [Fact]
    public void GetImportedDlls_ThrowsInvalidData_ForInvalidPE()
    {
        var tempPath = Path.GetTempFileName();
        _tempFiles.Add(tempPath);
        File.WriteAllBytes(tempPath, [0x00, 0x01, 0x02, 0x03]);
        
        Assert.Throws<InvalidDataException>(() => _analyzer.GetImportedDlls(tempPath));
    }

    public void Dispose()
    {
        foreach (var tempPath in _tempFiles)
        {
            try
            {
                if (File.Exists(tempPath))
                    File.Delete(tempPath);
            }
            catch
            {
                // Ignore cleanup errors
            }
        }
    }
}
