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

- **Global Profile Settings** - 40+ driver settings: Performance, Quality, Display, DLSS, VR
- **Game Profiles** - Auto-detect games from Steam/Epic/GOG, per-game settings, 5000+ profiles
- **Driver Updater** - Check and download Game Ready/Studio drivers directly from NVIDIA
- **DLSS Overrides** - Apply DLSS presets to any game, bypass NVIDIA's whitelist
- **System Tray** - Start with Windows, minimize to tray

---

## Requirements

- Windows 10/11 (64-bit)
- NVIDIA GPU with driver 500.0+

---

## Installation

Download `NoVidiaApp.exe` from the [latest release](https://github.com/nightstorm1000/NoVidiaApp/releases/latest). Run it. Done.

---

## Building

Requires .NET 10 SDK.

```powershell
git clone https://github.com/nightstorm1000/NoVidiaApp.git
cd NoVidiaApp
dotnet build
dotnet run --project src/NoVidiaApp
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
