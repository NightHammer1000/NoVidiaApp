#nullable enable

namespace NoVidiaApp.Core.Models.Retro;

/// <summary>
/// Configuration settings for dgVoodoo2 (DirectX 5-11 and Glide translation layer).
/// </summary>
public sealed record DgVoodooSettings
{
    /// <summary>
    /// Output API to use (e.g., "Direct3D 11", "Direct3D 12", "Vulkan").
    /// </summary>
    public required string OutputAPI { get; init; }

    /// <summary>
    /// Emulated video card (e.g., "GeForce4 MX", "GeForce3", "Radeon 8500").
    /// </summary>
    public required string VideoCard { get; init; }

    /// <summary>
    /// Resolution string (e.g., "1920x1080", "1024x768").
    /// </summary>
    public required string Resolution { get; init; }

    /// <summary>
    /// Texture filtering mode (e.g., "Bilinear", "Trilinear", "Anisotropic").
    /// </summary>
    public required string Filtering { get; init; }

    /// <summary>
    /// Antialiasing mode (e.g., "Off", "2x", "4x", "8x").
    /// </summary>
    public required string Antialiasing { get; init; }

    /// <summary>
    /// Scaling mode for resolution changes (e.g., "Centered", "Stretched", "Aspect Ratio").
    /// </summary>
    public required string ScalingMode { get; init; }

    /// <summary>
    /// Brightness adjustment (-100 to 100).
    /// </summary>
    public required int Brightness { get; init; }

    /// <summary>
    /// Frame rate limit (0 = unlimited).
    /// </summary>
    public required int FpsLimit { get; init; }
}
