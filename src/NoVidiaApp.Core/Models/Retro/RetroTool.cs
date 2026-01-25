#nullable enable

namespace NoVidiaApp.Core.Models.Retro;

/// <summary>
/// Enumeration of supported retro gaming tools for DirectX compatibility.
/// </summary>
public enum RetroTool
{
    /// <summary>
    /// DXVK - Vulkan-based DirectX 9-11 translation layer.
    /// </summary>
    Dxvk,

    /// <summary>
    /// dgVoodoo2 - DirectX 5-11 and Glide translation layer.
    /// </summary>
    DgVoodoo
}
