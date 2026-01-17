# NoVidiaApp

<div align="center">

![NoVidiaApp](icon.png)

**NVIDIA GPU control center for Windows**

[![CI Build](https://github.com/nightstorm1000/NoVidiaApp/actions/workflows/ci.yml/badge.svg)](https://github.com/nightstorm1000/NoVidiaApp/actions/workflows/ci.yml)
[![Release](https://github.com/nightstorm1000/NoVidiaApp/actions/workflows/release.yml/badge.svg)](https://github.com/nightstorm1000/NoVidiaApp/releases)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![Ko-Fi](https://img.shields.io/badge/Ko--fi-F16061?style=flat&logo=ko-fi&logoColor=white)](https://ko-fi.com/nightstorm1000)

[Download Latest Release](https://github.com/nightstorm1000/NoVidiaApp/releases/latest) | [Support on Ko-fi](https://ko-fi.com/nightstorm1000)

</div>

---

## Why NoVidiaApp?

Tired of the NVIDIA App and GeForce Experience?

| NVIDIA App Problem | NoVidiaApp Solution |
|-------------------|---------------------|
| **3-15% FPS loss** from Game Filters enabled by default | No overlay, no filters, no performance impact |
| **DLSS whitelist restrictions** block features on non-approved games | Apply DLSS overrides to ANY game, no whitelist |
| **Telemetry services** collecting hardware/software/usage data | Zero telemetry, zero data collection, fully offline |
| **Bloated 500MB+ install** with background services | Single portable executable, no services, no install |
| **Settings don't persist** or conflict between App/NVCP/Inspector | Direct NvAPI access, settings actually stick |
| **Overlay causes crashes** and recording failures | No overlay at all |
| **Forced driver updates** through Windows Update breaking systems | You control when and what to update |
| **Missing Control Panel features** in the "unified" App | Access driver settings the NVIDIA App hides from you |

NoVidiaApp talks directly to your driver through NvAPI. No middleman, no bloat, no telemetry.

---

## Features

### Global Profile Settings
Manage global NVIDIA driver settings with a categorized interface:

| Category | Settings |
|----------|----------|
| **Performance** | Power Management, Low Latency Mode, Shader Cache, Frame Rate Limiter, Resizable BAR, Threaded Optimization |
| **Quality** | Anisotropic Filtering, Texture Filtering, Antialiasing, FXAA, Ambient Occlusion, NVIDIA Image Scaling |
| **Display** | V-Sync, G-SYNC Mode, Triple Buffering, Vulkan/OpenGL Present Method |
| **DLSS** | Super Resolution, Ray Reconstruction, Frame Generation, Multi-Frame Gen (RTX 50), Presets, Smooth Motion, RTX HDR |
| **VR** | Pre-Rendered Frames |

### Game Profiles
- Auto-detect installed games from Steam, Epic Games, and GOG
- Per-game profile management
- Search and filter through 5000+ driver profiles

### Driver Updater
- Automatic GPU detection
- Game Ready and Studio driver update checks
- Direct download from NVIDIA
- One-click or silent installation
- No GeForce Experience required

### Application Settings
- Start with Windows
- Start minimized to tray
- Minimize/close to tray

---

## Screenshots

*Coming soon*

---

## System Requirements

- Windows 10/11 (64-bit)
- NVIDIA GPU with driver version 500.0 or later
- Self-contained executable, no runtime required

---

## Installation

### Download Release
1. Download `NoVidiaApp.exe` from the [latest release](https://github.com/nightstorm1000/NoVidiaApp/releases/latest)
2. Run it. No installation required.

### Build from Source
```powershell
git clone https://github.com/nightstorm1000/NoVidiaApp.git
cd NoVidiaApp

dotnet run --project src/NoVidiaApp

# Or publish a release build
dotnet publish src/NoVidiaApp -c Release
```

---

## Architecture

```
┌─────────────────────────────────────────────────┐
│   UI Layer: Avalonia UI + CommunityToolkit.Mvvm │
├─────────────────────────────────────────────────┤
│   Core Layer: Async Services + Business Logic   │
├─────────────────────────────────────────────────┤
│   Native Layer: NvApiExecutor + NvAPIWrapper    │
├─────────────────────────────────────────────────┤
│              NVIDIA Driver API                  │
└─────────────────────────────────────────────────┘
```

### Design Decisions
- **Serialized Async Execution** - NvAPI calls serialized on a dedicated thread
- **Curated Settings** - 40+ settings with descriptions
- **Embedded Resources** - Settings definitions bundled into single executable
- **Virtualized Lists** - Handles 5000+ profiles without lag

---

## Development

### Prerequisites
- .NET 10 SDK
- Visual Studio 2022 / VS Code / Rider

### Commands
```powershell
dotnet restore
dotnet build
dotnet run --project src/NoVidiaApp
dotnet test
dotnet publish src/NoVidiaApp -c Release
```

### Project Structure
```
NoVidiaApp/
├── src/
│   ├── NoVidiaApp/           # Avalonia UI application
│   │   ├── Views/            # AXAML views
│   │   ├── ViewModels/       # MVVM ViewModels
│   │   └── Styles/           # CyberGlass theme
│   ├── NoVidiaApp.Core/      # Business logic & services
│   │   ├── Services/         # Driver, Settings, GPU services
│   │   ├── Models/           # Data models
│   │   └── Data/             # Curated settings JSON
│   └── NoVidiaApp.Native/    # NvAPI wrapper layer
├── tests/
│   └── NoVidiaApp.Tests/     # Unit tests
└── .github/
    └── workflows/            # CI/CD pipelines
```

---

## Contributing

1. Fork the repository
2. Create a feature branch
3. Commit your changes
4. Open a Pull Request

---

## Support

[![Ko-Fi](https://ko-fi.com/img/githubbutton_sm.svg)](https://ko-fi.com/nightstorm1000)

---

## License

MIT License - see [LICENSE](LICENSE).

---

## Acknowledgments

- [NVIDIA Profile Inspector](https://github.com/Orbmu2k/nvidiaProfileInspector) - The original. Years of reverse-engineering work to document driver setting IDs and values. This project wouldn't exist without it.
- [NvAPIWrapper](https://github.com/falahati/NvAPIWrapper) - .NET wrapper for NVIDIA NVAPI
- [Avalonia UI](https://avaloniaui.net/) - Cross-platform .NET UI framework
- [CommunityToolkit.Mvvm](https://github.com/CommunityToolkit/dotnet) - MVVM toolkit

---

## AI Disclosure

This project was built with AI assistance:

| AI | Role |
|----|------|
| **Claude** (Anthropic) | Planning, Architecture, Implementation, Documentation |
| **ChatGPT** (OpenAI) | Planning, Review, Refinement |
| **Gemini** (Google) | Research, Planning, Validation |

If you have a problem with AI-assisted development, this project isn't for you. Don't open issues about it. Fork it or move on.

Bug reports and feature requests are welcome.
