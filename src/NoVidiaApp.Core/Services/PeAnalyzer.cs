#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NoVidiaApp.Core.Models.Retro;

namespace NoVidiaApp.Core.Services;

/// <summary>
/// Service for parsing Windows Portable Executable (PE) files to extract architecture,
/// imported DLLs, and DirectX version information.
/// </summary>
/// <remarks>
/// This service performs read-only parsing of PE files without loading them into memory
/// for execution. It extracts:
/// - Processor architecture (x86 vs x64) from IMAGE_FILE_HEADER.Machine
/// - Imported DLL names from the Import Directory Table
/// - DirectX versions by filtering imports for known D3D DLLs
/// </remarks>
public sealed class PeAnalyzer
{
    private const ushort MzSignature = 0x5A4D; // "MZ"
    private const uint PeSignature = 0x00004550; // "PE\0\0"
    private const ushort Machine_I386 = 0x014c; // x86
    private const ushort Machine_AMD64 = 0x8664; // x64
    private const ushort Pe32Magic = 0x010b;
    private const ushort Pe32PlusMagic = 0x020b;

    private static readonly HashSet<string> D3dDlls = new(StringComparer.OrdinalIgnoreCase)
    {
        "d3d8.dll",
        "d3d9.dll",
        "d3d10.dll",
        "d3d11.dll",
        "d3d12.dll",
        "ddraw.dll",
        "d3dim.dll"
    };

    /// <summary>
    /// Detects the processor architecture of a PE file.
    /// </summary>
    /// <param name="exePath">Path to the executable file.</param>
    /// <returns>The processor architecture (X86 or X64).</returns>
    /// <exception cref="FileNotFoundException">Thrown if the file does not exist.</exception>
    /// <exception cref="InvalidDataException">Thrown if the file is not a valid PE.</exception>
    public ProcessorArchitecture GetBitness(string exePath)
    {
        if (!File.Exists(exePath))
            throw new FileNotFoundException($"Executable not found: {exePath}");

        using var fs = new FileStream(exePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var reader = new BinaryReader(fs);

        // Read DOS header
        var dosSignature = reader.ReadUInt16();
        if (dosSignature != MzSignature)
            throw new InvalidDataException($"Invalid PE file: missing MZ signature at {exePath}");

        // Seek to e_lfanew (offset 0x3C)
        fs.Seek(0x3C, SeekOrigin.Begin);
        var peOffset = reader.ReadUInt32();

        // Seek to PE signature
        fs.Seek(peOffset, SeekOrigin.Begin);
        var peSignature = reader.ReadUInt32();
        if (peSignature != PeSignature)
            throw new InvalidDataException($"Invalid PE file: missing PE signature at offset {peOffset} in {exePath}");

        // Read IMAGE_FILE_HEADER.Machine (immediately after PE signature)
        var machine = reader.ReadUInt16();

        return machine switch
        {
            Machine_I386 => ProcessorArchitecture.X86,
            Machine_AMD64 => ProcessorArchitecture.X64,
            _ => throw new InvalidDataException($"Unknown machine type: 0x{machine:X4} in {exePath}")
        };
    }

    /// <summary>
    /// Extracts the list of imported DLL names from a PE file.
    /// </summary>
    /// <param name="exePath">Path to the executable file.</param>
    /// <returns>A read-only list of imported DLL names (case-insensitive, may be empty).</returns>
    /// <exception cref="FileNotFoundException">Thrown if the file does not exist.</exception>
    /// <exception cref="InvalidDataException">Thrown if the file is not a valid PE.</exception>
    public IReadOnlyList<string> GetImportedDlls(string exePath)
    {
        if (!File.Exists(exePath))
            throw new FileNotFoundException($"Executable not found: {exePath}");

        using var fs = new FileStream(exePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var reader = new BinaryReader(fs);

        // Read DOS header
        var dosSignature = reader.ReadUInt16();
        if (dosSignature != MzSignature)
            throw new InvalidDataException($"Invalid PE file: missing MZ signature at {exePath}");

        // Seek to e_lfanew
        fs.Seek(0x3C, SeekOrigin.Begin);
        var peOffset = reader.ReadUInt32();

        // Seek to PE signature
        fs.Seek(peOffset, SeekOrigin.Begin);
        var peSignature = reader.ReadUInt32();
        if (peSignature != PeSignature)
            throw new InvalidDataException($"Invalid PE file: missing PE signature at offset {peOffset} in {exePath}");

        // Read IMAGE_FILE_HEADER
        var machine = reader.ReadUInt16();
        var numberOfSections = reader.ReadUInt16();
        fs.Seek(12, SeekOrigin.Current); // Skip TimeDateStamp, PointerToSymbolTable, NumberOfSymbols
        var sizeOfOptionalHeader = reader.ReadUInt16();

        // Read Optional Header Magic to determine PE32 vs PE32+
        var optionalHeaderStart = fs.Position;
        var magic = reader.ReadUInt16();
        var isPe32Plus = magic == Pe32PlusMagic;

        // Seek to DataDirectory[1] (Import Table)
        // PE32: at offset +104 from Optional Header start
        // PE32+: at offset +120 from Optional Header start
        var dataDirectoryOffset = isPe32Plus ? 120 : 104;
        fs.Seek(optionalHeaderStart + dataDirectoryOffset, SeekOrigin.Begin);

        var importTableRva = reader.ReadUInt32();
        var importTableSize = reader.ReadUInt32();

        if (importTableRva == 0 || importTableSize == 0)
            return [];

        // Read section headers to build RVA->FileOffset mapping
        var sectionHeaderStart = peOffset + 4 + 20; // After PE sig + FILE_HEADER
        var sections = new List<(uint VirtualAddress, uint VirtualSize, uint PointerToRawData, uint SizeOfRawData)>();
        
        fs.Seek(sectionHeaderStart, SeekOrigin.Begin);
        for (int i = 0; i < numberOfSections; i++)
        {
            fs.Seek(sectionHeaderStart + (i * 40), SeekOrigin.Begin);
            var sectionName = reader.ReadBytes(8);
            var virtualSize = reader.ReadUInt32();
            var virtualAddress = reader.ReadUInt32();
            var sizeOfRawData = reader.ReadUInt32();
            var pointerToRawData = reader.ReadUInt32();
            sections.Add((virtualAddress, virtualSize, pointerToRawData, sizeOfRawData));
        }

        // Convert import table RVA to file offset
        var importTableFileOffset = RvaToFileOffset(importTableRva, sections);
        if (importTableFileOffset == 0)
            return [];

        // Parse import directory table
        var dlls = new List<string>();
        fs.Seek(importTableFileOffset, SeekOrigin.Begin);

        while (true)
        {
            var importLookupTableRva = reader.ReadUInt32();
            if (importLookupTableRva == 0)
                break; // End of import directory

            fs.Seek(8, SeekOrigin.Current); // Skip TimeDateStamp, ForwarderChain
            var nameRva = reader.ReadUInt32();
            fs.Seek(4, SeekOrigin.Current); // Skip ImportAddressTableRVA

            if (nameRva != 0)
            {
                var nameFileOffset = RvaToFileOffset(nameRva, sections);
                if (nameFileOffset != 0)
                {
                    var dllName = ReadNullTerminatedString(fs, reader, nameFileOffset);
                    if (!string.IsNullOrEmpty(dllName))
                        dlls.Add(dllName);
                }
            }
        }

        return dlls.AsReadOnly();
    }

    /// <summary>
    /// Detects DirectX versions used by the executable by examining imported DLLs.
    /// </summary>
    /// <param name="exePath">Path to the executable file.</param>
    /// <returns>A read-only list of detected D3D DLL names, or empty if none found.</returns>
    /// <exception cref="FileNotFoundException">Thrown if the file does not exist.</exception>
    /// <exception cref="InvalidDataException">Thrown if the file is not a valid PE.</exception>
    public IReadOnlyList<string> DetectD3DVersion(string exePath)
    {
        var imports = GetImportedDlls(exePath);
        var d3dImports = imports
            .Where(dll => D3dDlls.Contains(dll))
            .ToList();

        return d3dImports.AsReadOnly();
    }

    /// <summary>
    /// Converts a Relative Virtual Address (RVA) to a file offset using section information.
    /// </summary>
    private static uint RvaToFileOffset(uint rva, List<(uint VirtualAddress, uint VirtualSize, uint PointerToRawData, uint SizeOfRawData)> sections)
    {
        foreach (var (virtualAddress, virtualSize, pointerToRawData, sizeOfRawData) in sections)
        {
            // Check if RVA falls within this section
            if (rva >= virtualAddress && rva < virtualAddress + virtualSize)
            {
                var offset = rva - virtualAddress;
                return pointerToRawData + offset;
            }
        }

        return 0; // RVA not found in any section
    }

    /// <summary>
    /// Reads a null-terminated ASCII string from the file at the specified offset.
    /// </summary>
    private static string ReadNullTerminatedString(FileStream fs, BinaryReader reader, uint fileOffset)
    {
        fs.Seek(fileOffset, SeekOrigin.Begin);
        var bytes = new List<byte>();

        while (true)
        {
            var b = reader.ReadByte();
            if (b == 0)
                break;
            bytes.Add(b);
            if (bytes.Count > 256) // Safety limit
                break;
        }

        return Encoding.ASCII.GetString(bytes.ToArray());
    }
}
