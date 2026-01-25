#nullable enable

using System.IO;
using System.Text;

namespace NoVidiaApp.Tests.Retro;

/// <summary>
/// Helper class to construct minimal valid PE files for testing.
/// </summary>
public static class TestPeBuilder
{
    private const ushort MzSignature = 0x5A4D; // "MZ"
    private const uint PeSignature = 0x00004550; // "PE\0\0"
    private const ushort Pe32Magic = 0x010b;
    private const ushort Pe32PlusMagic = 0x020b;

    /// <summary>
    /// Creates a minimal valid PE file with specified machine type and imports.
    /// </summary>
    public static byte[] CreateMinimalPe(ushort machine, string[] imports)
    {
        var isPe32Plus = machine == 0x8664; // AMD64 uses PE32+
        var ms = new MemoryStream();
        var writer = new BinaryWriter(ms);

        // DOS Header (64 bytes minimum)
        writer.Write(MzSignature); // e_magic at 0x00
        for (int i = 2; i < 0x3C; i++) writer.Write((byte)0); // Padding
        writer.Write(0x80); // e_lfanew at 0x3C (PE signature at offset 0x80)
        for (int i = 0x40; i < 0x80; i++) writer.Write((byte)0); // Padding to PE offset

        // PE Signature at 0x80
        writer.Write(PeSignature);

        // IMAGE_FILE_HEADER (20 bytes)
        writer.Write(machine); // Machine at +0
        writer.Write((ushort)1); // NumberOfSections at +2
        writer.Write(0); // TimeDateStamp at +4
        writer.Write(0); // PointerToSymbolTable at +8
        writer.Write(0); // NumberOfSymbols at +12
        writer.Write((ushort)(isPe32Plus ? 240 : 224)); // SizeOfOptionalHeader at +16
        writer.Write((ushort)0x0002); // Characteristics at +18

        // Optional Header
        var optionalHeaderStart = ms.Position;
        writer.Write((ushort)(isPe32Plus ? Pe32PlusMagic : Pe32Magic)); // Magic at +0
        
        // Skip to DataDirectory[1] (Import Table)
        // PE32: at offset +104 from Optional Header start
        // PE32+: at offset +120 from Optional Header start
        var dataDirectoryOffset = isPe32Plus ? 120 : 104;
        var currentPos = (int)(ms.Position - optionalHeaderStart);
        
        for (int i = currentPos; i < dataDirectoryOffset; i++)
            writer.Write((byte)0);

        // DataDirectory[1] - Import Table (8 bytes: RVA + Size)
        var importTableRva = 0x2000; // RVA for import table
        writer.Write(importTableRva); // Import Table RVA
        writer.Write(imports.Length > 0 ? (uint)(imports.Length * 20 + 20) : 0u); // Size

        // Pad to section header
        var sectionHeaderStart = 0x80 + 4 + 20 + (isPe32Plus ? 240 : 224);
        while (ms.Position < sectionHeaderStart)
            writer.Write((byte)0);

        // Section Header (.text) - contains both code and import table
        var sectionName = ".text\0\0\0";
        writer.Write(Encoding.ASCII.GetBytes(sectionName));
        writer.Write(0x3000); // VirtualSize (large enough for imports)
        writer.Write(0x1000); // VirtualAddress
        writer.Write(0x3000); // SizeOfRawData
        writer.Write(0x400); // PointerToRawData (file offset where section starts)
        for (int i = 0; i < 12; i++) writer.Write((byte)0); // Relocations, etc.
        writer.Write(0x60000020); // Characteristics

        // Pad to section data start (0x400)
        while (ms.Position < 0x400)
            writer.Write((byte)0);

        // Import Directory Table at RVA 0x2000 (file offset 0x400 + 0x1000 = 0x1400)
        // But we need to account for the section's VirtualAddress
        // RVA 0x2000 - VirtualAddress 0x1000 = offset 0x1000 in section
        // File offset = PointerToRawData (0x400) + 0x1000 = 0x1400
        
        // Pad to import table position (0x400 + 0x1000)
        while (ms.Position < 0x1400)
            writer.Write((byte)0);

        // Import Directory Table
        if (imports.Length > 0)
        {
            // DLL names start after import directory entries
            var dllNamesRva = importTableRva + (uint)((imports.Length + 1) * 20);
            
            for (int i = 0; i < imports.Length; i++)
            {
                writer.Write(0); // ImportLookupTableRVA
                writer.Write(0); // TimeDateStamp
                writer.Write(0); // ForwarderChain
                writer.Write(dllNamesRva + (uint)(i * 256)); // NameRVA
                writer.Write(0); // ImportAddressTableRVA
            }
            
            // Null terminator entry
            for (int i = 0; i < 5; i++)
                writer.Write(0);

            // DLL name strings
            var dllNamesFileOffset = 0x400 + (dllNamesRva - 0x1000);
            while (ms.Position < dllNamesFileOffset)
                writer.Write((byte)0);

            foreach (var dll in imports)
            {
                writer.Write(Encoding.ASCII.GetBytes(dll));
                writer.Write((byte)0); // Null terminator
                
                // Pad to next 256-byte boundary
                var currentDllPos = ms.Position;
                var nextBoundary = ((currentDllPos + 255) / 256) * 256;
                while (ms.Position < nextBoundary)
                    writer.Write((byte)0);
            }
        }

        writer.Flush();
        return ms.ToArray();
    }
}
