namespace NoVidiaApp.Core.Data;

/// <summary>
/// Contains the curated settings JSON as an inline string to avoid embedded resource issues.
/// </summary>
internal static class CuratedSettingsData
{
    public const string Json = """
{
  "version": "1.0",
  "settings": [
    {
      "hexId": "0x1057EB71",
      "name": "Power Management Mode",
      "description": "Controls how the GPU manages power. 'Prefer Maximum Performance' keeps the GPU at full speed.",
      "category": "Performance",
      "subcategory": "Power",
      "defaultValue": 5,
      "values": [
        { "value": 0, "name": "Adaptive" },
        { "value": 1, "name": "Prefer Maximum Performance" },
        { "value": 2, "name": "Driver Controlled" },
        { "value": 3, "name": "Prefer Consistent Performance" },
        { "value": 4, "name": "Prefer Minimum Power" },
        { "value": 5, "name": "Optimal Power", "description": "Default" }
      ]
    },
    {
      "hexId": "0x20C1221E",
      "name": "Threaded Optimization",
      "description": "Multi-threaded optimization for OpenGL applications.",
      "category": "Performance",
      "subcategory": "Power",
      "defaultValue": 0,
      "values": [
        { "value": 0, "name": "Auto", "description": "Default" },
        { "value": 1, "name": "On" },
        { "value": 2, "name": "Off" }
      ]
    },
    {
      "hexId": "0x007BA09E",
      "name": "Maximum Pre-Rendered Frames",
      "description": "Number of frames the CPU can prepare ahead. Lower = less latency.",
      "category": "Performance",
      "subcategory": "Latency",
      "defaultValue": 0,
      "values": [
        { "value": 0, "name": "Application Controlled", "description": "Default" },
        { "value": 1, "name": "1" },
        { "value": 2, "name": "2" },
        { "value": 3, "name": "3" },
        { "value": 4, "name": "4" }
      ]
    },
    {
      "hexId": "0x10835000",
      "name": "Low Latency Mode",
      "description": "Reduces input lag by limiting pre-rendered frames. Ultra requires driver support.",
      "category": "Performance",
      "subcategory": "Latency",
      "defaultValue": 0,
      "values": [
        { "value": 0, "name": "Off", "description": "Default" },
        { "value": 1, "name": "On" },
        { "value": 2, "name": "Ultra" }
      ]
    },
    {
      "hexId": "0x00AC8497",
      "name": "Shader Cache Size",
      "description": "Maximum size of the shader cache in MB.",
      "category": "Performance",
      "subcategory": "Shader Cache",
      "defaultValue": 8192,
      "values": [
        { "value": 0, "name": "Disabled" },
        { "value": 1024, "name": "1 GB" },
        { "value": 2048, "name": "2 GB" },
        { "value": 4096, "name": "4 GB" },
        { "value": 8192, "name": "8 GB", "description": "Default" },
        { "value": 10240, "name": "10 GB" },
        { "value": 20480, "name": "20 GB" },
        { "value": 51200, "name": "50 GB" },
        { "value": 102400, "name": "100 GB" },
        { "value": 4294967295, "name": "Unlimited" }
      ]
    },
    {
      "hexId": "0x10835002",
      "name": "Frame Rate Limiter",
      "description": "Caps the maximum frame rate.",
      "category": "Performance",
      "subcategory": "Frame Rate",
      "defaultValue": 0,
      "values": [
        { "value": 0, "name": "Off", "description": "Default" },
        { "value": 30, "name": "30 FPS" },
        { "value": 60, "name": "60 FPS" },
        { "value": 120, "name": "120 FPS" },
        { "value": 144, "name": "144 FPS" },
        { "value": 165, "name": "165 FPS" },
        { "value": 240, "name": "240 FPS" }
      ]
    },
    {
      "hexId": "0x10835005",
      "name": "Background Frame Rate Limit",
      "description": "Limits FPS when the game is in the background.",
      "category": "Performance",
      "subcategory": "Frame Rate",
      "defaultValue": 0,
      "values": [
        { "value": 0, "name": "Off", "description": "Default" },
        { "value": 20, "name": "20 FPS" },
        { "value": 30, "name": "30 FPS" },
        { "value": 60, "name": "60 FPS" }
      ]
    },
    {
      "hexId": "0x000F00BA",
      "name": "Resizable BAR",
      "description": "Enable rBAR for non-whitelisted games. NVIDIA only enables rBAR by default for tested games.",
      "category": "Performance",
      "subcategory": "Resizable BAR",
      "defaultValue": 0,
      "values": [
        { "value": 0, "name": "Disabled", "description": "Default" },
        { "value": 1, "name": "Enabled" }
      ]
    },
    {
      "hexId": "0x000F00FF",
      "name": "Resizable BAR - Size Limit",
      "description": "VRAM chunk size CPU can access. Higher may improve performance but can cause stutters on low VRAM GPUs.",
      "category": "Performance",
      "subcategory": "Resizable BAR",
      "defaultValue": 0,
      "values": [
        { "value": 0, "name": "Default" },
        { "value": 209715200, "name": "200 MB", "description": "Returnal, Diablo 4" },
        { "value": 1073741824, "name": "1 GB", "description": "Common default" },
        { "value": 1610612736, "name": "1.5 GB", "description": "NVIDIA default" },
        { "value": 2147483648, "name": "2 GB" }
      ]
    },
    {
      "hexId": "0x00E942FC",
      "name": "Resizable BAR - Intel CPU Exclusion",
      "description": "Disables rBAR on Intel CPU platforms. Some Intel CPUs have issues with rBAR in certain games.",
      "category": "Performance",
      "subcategory": "Resizable BAR",
      "defaultValue": 0,
      "values": [
        { "value": 0, "name": "Allow Intel", "description": "Default" },
        { "value": 1, "name": "Disallow Intel", "description": "Disable rBAR for Intel CPUs" }
      ]
    },
    {
      "hexId": "0x00E942FE",
      "name": "Resizable BAR - DirectX Laptop Workaround",
      "description": "Workaround for rBAR issues on laptops with DirectX games.",
      "category": "Performance",
      "subcategory": "Resizable BAR",
      "defaultValue": 0,
      "values": [
        { "value": 0, "name": "Disabled", "description": "Default" },
        { "value": 1, "name": "Enabled" }
      ]
    },
    {
      "hexId": "0x20FEAF0D",
      "name": "Resizable BAR - Vulkan Laptop Workaround",
      "description": "Workaround for rBAR issues on laptops with Vulkan games.",
      "category": "Performance",
      "subcategory": "Resizable BAR",
      "defaultValue": 0,
      "values": [
        { "value": 0, "name": "Disabled", "description": "Default" },
        { "value": 1, "name": "Enabled" }
      ]
    },
    {
      "hexId": "0x101E61A9",
      "name": "Anisotropic Filtering",
      "description": "Improves texture quality at oblique angles. Works with DX9-DX12 and OpenGL. Does not affect Vulkan.",
      "category": "Quality",
      "subcategory": "Texture Filtering",
      "defaultValue": 1,
      "values": [
        { "value": 0, "name": "Off" },
        { "value": 1, "name": "Application Controlled", "description": "Default" },
        { "value": 2, "name": "2x" },
        { "value": 4, "name": "4x" },
        { "value": 8, "name": "8x" },
        { "value": 16, "name": "16x" }
      ]
    },
    {
      "hexId": "0x00CE2691",
      "name": "Texture Filtering Quality",
      "description": "Controls trilinear and anisotropic optimizations. DirectX only.",
      "category": "Quality",
      "subcategory": "Texture Filtering",
      "defaultValue": 0,
      "values": [
        { "value": 4294967286, "name": "High Quality" },
        { "value": 0, "name": "Quality", "description": "Default" },
        { "value": 10, "name": "Performance" },
        { "value": 20, "name": "High Performance" }
      ]
    },
    {
      "hexId": "0x0019BB68",
      "name": "Texture Filtering - Negative LOD Bias",
      "description": "Controls texture sharpening via LOD bias. OpenGL only.",
      "category": "Quality",
      "subcategory": "Texture Filtering",
      "defaultValue": 0,
      "values": [
        { "value": 0, "name": "Allow", "description": "Default" },
        { "value": 1, "name": "Clamp" }
      ]
    },
    {
      "hexId": "0x107EFC5B",
      "name": "Antialiasing Mode",
      "description": "Override or enhance game AA. DX9 and OpenGL only - no effect on DX10+.",
      "category": "Quality",
      "subcategory": "Antialiasing",
      "defaultValue": 0,
      "values": [
        { "value": 0, "name": "Application Controlled", "description": "Default" },
        { "value": 1, "name": "Override" },
        { "value": 2, "name": "Enhance" }
      ]
    },
    {
      "hexId": "0x107D639D",
      "name": "Antialiasing - Gamma Correction",
      "description": "Gamma-correct AA blending. DX9 and OpenGL only.",
      "category": "Quality",
      "subcategory": "Antialiasing",
      "defaultValue": 0,
      "values": [
        { "value": 0, "name": "Off", "description": "Default" },
        { "value": 1, "name": "On (if FOS)" },
        { "value": 2, "name": "On (Always)" }
      ]
    },
    {
      "hexId": "0x1074C972",
      "name": "FXAA",
      "description": "Inject Fast Approximate Anti-Aliasing. DX9-DX11 and OpenGL only - no effect on DX12/Vulkan.",
      "category": "Quality",
      "subcategory": "Antialiasing",
      "defaultValue": 0,
      "values": [
        { "value": 0, "name": "Off", "description": "Default" },
        { "value": 1, "name": "On" }
      ]
    },
    {
      "hexId": "0x00667329",
      "name": "Ambient Occlusion",
      "description": "Injects HBAO+ into games. DX9 only - no effect on DX10+. Requires per-game compatibility flags.",
      "category": "Quality",
      "subcategory": "Enhancement",
      "defaultValue": 0,
      "values": [
        { "value": 0, "name": "Off", "description": "Default" },
        { "value": 1, "name": "Low", "description": "HBAO+ Performance" },
        { "value": 2, "name": "Medium", "description": "HBAO+ Quality" },
        { "value": 3, "name": "High", "description": "HBAO+ High Quality" }
      ]
    },
    {
      "hexId": "0x10444444",
      "name": "NVIDIA Image Scaling (NIS)",
      "description": "GPU upscaling and sharpening for improved performance.",
      "category": "Quality",
      "subcategory": "Enhancement",
      "defaultValue": 0,
      "values": [
        { "value": 0, "name": "Off", "description": "Default" },
        { "value": 1, "name": "On" }
      ]
    },
    {
      "hexId": "0x00A879CF",
      "name": "Vertical Sync",
      "description": "Synchronizes frames with monitor refresh rate.",
      "category": "Display",
      "subcategory": "V-Sync",
      "defaultValue": 1620850322,
      "values": [
        { "value": 1620850322, "name": "Use Application Setting", "description": "Default" },
        { "value": 138610503, "name": "Off" },
        { "value": 1200392512, "name": "On" },
        { "value": 411601032, "name": "Fast" },
        { "value": 845873732, "name": "1/2 Refresh Rate" },
        { "value": 1899903009, "name": "1/3 Refresh Rate" },
        { "value": 322781782, "name": "1/4 Refresh Rate" }
      ]
    },
    {
      "hexId": "0x005A375C",
      "name": "Vertical Sync - Adaptive",
      "description": "Enables adaptive V-Sync. Allows tearing below refresh rate.",
      "category": "Display",
      "subcategory": "V-Sync",
      "defaultValue": 2527334519,
      "values": [
        { "value": 2527334519, "name": "Off", "description": "Default" },
        { "value": 2576646788, "name": "On (Fast Sync)" }
      ]
    },
    {
      "hexId": "0x20FDD1F9",
      "name": "Triple Buffering",
      "description": "Reduces stuttering with V-Sync enabled. OpenGL only.",
      "category": "Display",
      "subcategory": "V-Sync",
      "defaultValue": 0,
      "values": [
        { "value": 0, "name": "Off", "description": "Default" },
        { "value": 1, "name": "On" }
      ]
    },
    {
      "hexId": "0x1194F158",
      "name": "G-SYNC Mode",
      "description": "Variable refresh rate display synchronization.",
      "category": "Display",
      "subcategory": "G-SYNC",
      "defaultValue": 1,
      "values": [
        { "value": 0, "name": "Disabled" },
        { "value": 1, "name": "Fullscreen Only", "description": "Default" },
        { "value": 2, "name": "Fullscreen and Windowed" }
      ]
    },
    {
      "hexId": "0x1094F157",
      "name": "G-SYNC Indicator",
      "description": "Shows on-screen indicator when G-SYNC is active.",
      "category": "Display",
      "subcategory": "G-SYNC",
      "defaultValue": 1,
      "values": [
        { "value": 0, "name": "Off" },
        { "value": 1, "name": "On", "description": "Default" }
      ]
    },
    {
      "hexId": "0x20D690F8",
      "name": "Vulkan/OpenGL Present Method",
      "description": "Controls how Vulkan and OpenGL applications present frames. Native allows exclusive fullscreen, DXGI uses DirectX swapchain.",
      "category": "Display",
      "subcategory": "Present Method",
      "defaultValue": 2,
      "values": [
        { "value": 0, "name": "Prefer Native", "description": "Force native present (exclusive fullscreen)" },
        { "value": 1, "name": "Prefer DXGI Swapchain", "description": "Force DirectX present layer" },
        { "value": 2, "name": "Auto", "description": "Default" }
      ]
    },
    {
      "hexId": "0x20324987",
      "name": "Vulkan/OpenGL Present Method - Flags",
      "description": "Advanced flags for present method behavior. Values can be combined (bitmask). Also known as OGL_DX_PRESENT_DEBUG.",
      "category": "Display",
      "subcategory": "Present Method",
      "defaultValue": 0,
      "values": [
        { "value": 0, "name": "None", "description": "Default - Clear all debug bits" },
        { "value": 1, "name": "Disable Fullscreen Optimization", "description": "DISABLE_FULLSCREEN_OPT" },
        { "value": 2, "name": "Disable Present Thread", "description": "DISABLE_THREAD" },
        { "value": 4, "name": "Enable Direct Flip Always", "description": "ENABLE_DFLIP_ALWAYS" },
        { "value": 8, "name": "Enable Non-Stereo DX Present", "description": "ENABLE_NON_STEREO" },
        { "value": 524288, "name": "Allow DXVK Promotion", "description": "0x80000" },
        { "value": 524292, "name": "Allow DXVK to DXGI/DirectFlip", "description": "0x80004 - Recommended for DXVK" },
        { "value": 268435456, "name": "Enable Win7 Fullscreen Stereo", "description": "0x10000000" }
      ]
    },
    {
      "hexId": "0x2072C5A3",
      "name": "OpenGL GDI Compatibility",
      "description": "Controls OpenGL and GDI rendering compatibility.",
      "category": "Display",
      "subcategory": "Present Method",
      "defaultValue": 2,
      "values": [
        { "value": 0, "name": "Prefer Disabled" },
        { "value": 1, "name": "Prefer Enabled" },
        { "value": 2, "name": "Auto", "description": "Default" }
      ]
    },
    {
      "hexId": "0x10E41E01",
      "name": "DLSS Super Resolution Override",
      "description": "Override game's DLSS with latest driver version.",
      "category": "Dlss",
      "subcategory": "Super Resolution",
      "defaultValue": 0,
      "values": [
        { "value": 0, "name": "Off", "description": "Default" },
        { "value": 1, "name": "On" }
      ]
    },
    {
      "hexId": "0x10E41E02",
      "name": "DLSS Ray Reconstruction Override",
      "description": "Override game's DLSS-RR with latest driver version.",
      "category": "Dlss",
      "subcategory": "Ray Reconstruction",
      "defaultValue": 0,
      "values": [
        { "value": 0, "name": "Off", "description": "Default" },
        { "value": 1, "name": "On" }
      ]
    },
    {
      "hexId": "0x10E41E03",
      "name": "DLSS Frame Generation Override",
      "description": "Override game's DLSS-FG with latest driver version.",
      "category": "Dlss",
      "subcategory": "Frame Generation",
      "defaultValue": 0,
      "values": [
        { "value": 0, "name": "Off", "description": "Default" },
        { "value": 1, "name": "On" }
      ]
    },
    {
      "hexId": "0x104D6667",
      "name": "DLSS-FG Multi-Frame Generation",
      "description": "Number of frames to generate per real frame. RTX 50 series only.",
      "category": "Dlss",
      "subcategory": "Frame Generation",
      "defaultValue": 0,
      "values": [
        { "value": 0, "name": "Default" },
        { "value": 1, "name": "2x" },
        { "value": 2, "name": "3x" },
        { "value": 3, "name": "4x" }
      ]
    },
    {
      "hexId": "0x10E41DF3",
      "name": "DLSS Preset",
      "description": "Force a specific DLSS render preset. Presets J-M are DLSS 4 Transformer models for RTX 40/50 series.",
      "category": "Dlss",
      "subcategory": "Super Resolution",
      "defaultValue": 0,
      "values": [
        { "value": 0, "name": "Default" },
        { "value": 1, "name": "Preset A", "description": "Sharper, more artifacts" },
        { "value": 2, "name": "Preset B" },
        { "value": 3, "name": "Preset C" },
        { "value": 4, "name": "Preset D", "description": "Balanced, commonly recommended" },
        { "value": 5, "name": "Preset E", "description": "Current default for most games" },
        { "value": 6, "name": "Preset F", "description": "Smoother, less artifacts" },
        { "value": 7, "name": "Preset G", "description": "Reserved" },
        { "value": 8, "name": "Preset H", "description": "Reserved" },
        { "value": 9, "name": "Preset I", "description": "Reserved" },
        { "value": 10, "name": "Preset J (DLSS 4)", "description": "Transformer model - RTX 40/50" },
        { "value": 11, "name": "Preset K (DLSS 4)", "description": "Transformer model - RTX 40/50" },
        { "value": 12, "name": "Preset L (DLSS 4)", "description": "Transformer model - RTX 40/50" },
        { "value": 13, "name": "Preset M (DLSS 4)", "description": "Transformer model - RTX 40/50" },
        { "value": 14, "name": "Preset N", "description": "Reserved" },
        { "value": 15, "name": "Preset O", "description": "Reserved" },
        { "value": 16777215, "name": "Always Use Latest" }
      ]
    },
    {
      "hexId": "0x10AFB768",
      "name": "DLSS Quality Mode",
      "description": "Force a specific DLSS quality level.",
      "category": "Dlss",
      "subcategory": "Super Resolution",
      "defaultValue": 3,
      "values": [
        { "value": 0, "name": "Performance" },
        { "value": 1, "name": "Balanced" },
        { "value": 2, "name": "Quality" },
        { "value": 3, "name": "Application Controlled", "description": "Default" },
        { "value": 4, "name": "DLAA" },
        { "value": 5, "name": "Ultra Performance" }
      ]
    },
    {
      "hexId": "0x10E41DF7",
      "name": "DLSS-RR Preset",
      "description": "Force a specific DLSS Ray Reconstruction render preset. Presets J-M are DLSS 4 Transformer models.",
      "category": "Dlss",
      "subcategory": "Ray Reconstruction",
      "defaultValue": 0,
      "values": [
        { "value": 0, "name": "Default" },
        { "value": 1, "name": "Preset A" },
        { "value": 2, "name": "Preset B" },
        { "value": 3, "name": "Preset C" },
        { "value": 4, "name": "Preset D" },
        { "value": 5, "name": "Preset E" },
        { "value": 6, "name": "Preset F" },
        { "value": 7, "name": "Preset G", "description": "Reserved" },
        { "value": 8, "name": "Preset H", "description": "Reserved" },
        { "value": 9, "name": "Preset I", "description": "Reserved" },
        { "value": 10, "name": "Preset J (DLSS 4)", "description": "Transformer model" },
        { "value": 11, "name": "Preset K (DLSS 4)", "description": "Transformer model" },
        { "value": 12, "name": "Preset L (DLSS 4)", "description": "Transformer model" },
        { "value": 13, "name": "Preset M (DLSS 4)", "description": "Transformer model" },
        { "value": 14, "name": "Preset N", "description": "Reserved" },
        { "value": 15, "name": "Preset O", "description": "Reserved" },
        { "value": 16777215, "name": "Always Use Latest" }
      ]
    },
    {
      "hexId": "0x10BD9423",
      "name": "DLSS-RR Quality Mode",
      "description": "Force a specific DLSS Ray Reconstruction quality level.",
      "category": "Dlss",
      "subcategory": "Ray Reconstruction",
      "defaultValue": 3,
      "values": [
        { "value": 0, "name": "Performance" },
        { "value": 1, "name": "Balanced" },
        { "value": 2, "name": "Quality" },
        { "value": 3, "name": "Application Controlled", "description": "Default" },
        { "value": 4, "name": "DLAA" },
        { "value": 5, "name": "Ultra Performance" }
      ]
    },
    {
      "hexId": "0xB0D384C0",
      "name": "Smooth Motion",
      "description": "AI frame interpolation for non-DLSS games. RTX 40+ series.",
      "category": "Dlss",
      "subcategory": "AI Enhancement",
      "defaultValue": 0,
      "values": [
        { "value": 0, "name": "Off", "description": "Default" },
        { "value": 1, "name": "On" }
      ]
    },
    {
      "hexId": "0x00DD48FB",
      "name": "RTX HDR",
      "description": "AI-powered HDR conversion for SDR games.",
      "category": "Dlss",
      "subcategory": "AI Enhancement",
      "defaultValue": 0,
      "values": [
        { "value": 0, "name": "Off", "description": "Default" },
        { "value": 1, "name": "On" }
      ]
    },
    {
      "hexId": "0x00980880",
      "name": "RTX Digital Vibrance",
      "description": "Per-game digital vibrance enhancement.",
      "category": "Dlss",
      "subcategory": "AI Enhancement",
      "defaultValue": 0,
      "values": [
        { "value": 0, "name": "Off", "description": "Default" },
        { "value": 1, "name": "On" }
      ]
    },
    {
      "hexId": "0x10111133",
      "name": "VR Pre-Rendered Frames",
      "description": "Number of frames to pre-render for VR applications.",
      "category": "Vr",
      "defaultValue": 1,
      "values": [
        { "value": 0, "name": "Application Controlled" },
        { "value": 1, "name": "1", "description": "Default" },
        { "value": 2, "name": "2" },
        { "value": 3, "name": "3" }
      ]
    }
  ]
}
""";
}
