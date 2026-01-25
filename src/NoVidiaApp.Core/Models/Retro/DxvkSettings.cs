#nullable enable

namespace NoVidiaApp.Core.Models.Retro;

/// <summary>
/// Configuration settings for DXVK (Vulkan-based DirectX translation layer).
/// </summary>
public sealed record DxvkSettings
{
    /// <summary>
    /// Maximum frame rate cap (0 = unlimited).
    /// </summary>
    public required int MaxFrameRate { get; init; }

    /// <summary>
    /// Enable HDR output support.
    /// </summary>
    public required bool EnableHDR { get; init; }

    /// <summary>
    /// Vertical sync interval (0 = disabled, 1 = vsync, 2+ = adaptive).
    /// </summary>
    public required int SyncInterval { get; init; }

    /// <summary>
    /// Custom Vulkan device ID override (e.g., "10de:2504" for specific GPU).
    /// </summary>
    public string? CustomDeviceId { get; init; }

    /// <summary>
    /// Anisotropic filtering level (1-16).
    /// </summary>
    public required int SamplerAnisotropy { get; init; }

    /// <summary>
    /// Maximum Direct3D feature level to expose (e.g., "11_0", "12_1").
    /// </summary>
    public string? MaxFeatureLevel { get; init; }

    /// <summary>
    /// Shader model version to target (e.g., 5, 6).
    /// </summary>
    public int? ShaderModel { get; init; }

    /// <summary>
    /// Latency sleep duration in milliseconds for frame pacing.
    /// </summary>
    public string? LatencySleep { get; init; }
}
