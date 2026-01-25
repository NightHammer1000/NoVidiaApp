#nullable enable

namespace NoVidiaApp.Core.Models.Retro;

/// <summary>
/// Processor architecture for retro tool binaries.
/// Custom enum to avoid confusion with System.Runtime.InteropServices.Architecture.
/// </summary>
public enum ProcessorArchitecture
{
    /// <summary>
    /// 32-bit x86 architecture.
    /// </summary>
    X86,

    /// <summary>
    /// 64-bit x64 architecture.
    /// </summary>
    X64
}
