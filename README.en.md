<div align="center">

<img src="assets/AppIcon.png" alt="Lumio Logo" width="96" height="96" />

# Lumio

**Where light flows — a pure desktop theater for live TV.**

A modern, immersive Windows 11 IPTV desktop player built with **WinUI 3**, **.NET**, and **LibVLCSharp**.

English | [简体中文](README.md)

[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![Platform](https://img.shields.io/badge/Platform-Windows%2010%2F11%20(x64%20%7C%20x86%20%7C%20arm64)-0078D4?logo=windows)](https://github.com/hippieZhou/Lumio)
[![UI](https://img.shields.io/badge/UI-WinUI%203%20%7C%20Fluent%20Design-6366F1)](https://github.com/microsoft/WindowsAppSDK)
[![Engine](https://img.shields.io/badge/Engine-LibVLCSharp-FF8800)](https://github.com/videolan/libvlcsharp)

<br />
<br />

<a href="https://apps.microsoft.com/detail/9P391697N3N6?hl=en-us&gl=US">
  <img src="https://img.shields.io/badge/Microsoft%20Store-Get%20it%20from%20Microsoft-0078D4?style=for-the-badge&logo=microsoftstore&logoColor=white" alt="Get Lumio Player from Microsoft Store" height="40" />
</a>

</div>

---

## ✨ Preview

<div align="center">
  <img src="assets/Hom-en-US.png" alt="Lumio Main Interface" width="100%" />
</div>

---

## 🚀 Key Features

- **Immersive Active Theater**
  - Three-layer Z-Index floating layout: a borderless full-window video canvas, a frosted-glass (`BackdropBlurBrush`) side channel drawer, and a bottom floating control capsule.
  - Automatically fades out overlays and the cursor after 3 seconds of pointer inactivity, while staying pinned whenever hovering over the drawer or control capsule.
  - Full support for **Light** and **Dark** themes as well as **English / Simplified Chinese** localization.
- **Subscription Management & Local Persistence**
  - Import remote M3U / M3U8 subscription URLs or local M3U files, automatically parsed and persisted to a local SQLite database (EF Core).
  - Automatically merges duplicate channel names into selectable backup lines, with one-click source sync and last-played channel resume.
- **Smart Categories, EPG & Latency Probing**
  - Multilingual smart auto-categorization based on M3U groups and channel names (CCTV, Satellite, Sports, Movies, News, Documentary, Kids, Music, 4K HDR, Recent, Favorites, etc.).
  - Automatic XMLTV EPG parsing from `url-tvg` / `x-tvg-url` headers (supports `.xml` and `.xml.gz`) to display current program titles and progress bars.
  - Concurrent background latency probing (HTTP TTFB with TCP handshake fallback) and caching, supporting multi-line latency comparison and one-click re-probing.
- **High-Performance LibVLC Playback & Quality Enhancements**
  - Bundled with `VideoLAN.LibVLC.Windows` and Direct3D 11 hardware decoding (`d3d11va`).
  - Configurable deinterlacing (Off / Auto / Yadif 2x), video sharpening (with automatic 4K safeguard to prevent frame drops), live caching presets (Fast Switch / Balanced / Anti-Jitter), automatic HTTP reconnect, custom `User-Agent`, and dynamic range volume normalization.
  - Supports multiple video fill modes, **Fullscreen**, **Picture-in-Picture (CompactOverlay)**, and **Always on Top**.
- **Smooth Performance on Large Playlists**
  - Channel construction, category filtering, and search run asynchronously off the UI thread, paired with `ListView` virtualization, `x:Phase` incremental rendering, and `Shimmer` loading skeletons to keep thousands of channels responsive.

---

## ⌨️ Keyboard Shortcuts

| Shortcut / Gesture | Action |
| :--- | :--- |
| `Ctrl + F` | Open the drawer and focus the channel search box |
| `Space` | Play / Pause |
| `↑` / `↓` | Switch to previous / next channel |
| `Esc` | Exit Fullscreen or Picture-in-Picture mode |
| Double-click video | Toggle Fullscreen |
| Scroll on video | Adjust volume (±5%) |

---

## 📦 Build & Run Locally

### Prerequisites

- Windows 10 (1809 / Build 17763) or Windows 11
- [.NET SDK](https://dotnet.microsoft.com/download) (matching the target framework in `Lumio.WinUI.csproj`)
- Visual Studio 2022 / 2026 with the **Windows application development** and **.NET desktop development** workloads

### Build Steps

```bash
# 1. Clone the repository
git clone https://github.com/hippieZhou/Lumio.git
cd Lumio

# 2. Restore and build the WinUI desktop app (x64)
dotnet build src/Lumio.WinUI/Lumio.WinUI.csproj -c Debug -p:Platform=x64
```

You can also open `src/Lumio.slnx` directly in Visual Studio, set `Lumio.WinUI` as the startup project, and run on `x64` (or `arm64` / `x86`).

---

## 📺 Open-Source IPTV Repositories

> The list below only links to public third-party open-source IPTV aggregation repositories for reference. All content is maintained by its respective authors; please comply with local laws and regulations.

| Repository | Link | Description |
| :--- | :--- | :--- |
| **Collect-IPTV** | [zilong7728/Collect-IPTV](https://github.com/zilong7728/Collect-IPTV) | Community-collected IPTV playlist aggregation repository |
| **vbskycn/iptv** | [vbskycn/iptv](https://github.com/vbskycn/iptv) | Maintained IPv4 / IPv6 live TV streams and M3U subscriptions |
| **Tvlist-awesome-m3u-m3u8** | [imDazui/Tvlist-awesome-m3u-m3u8](https://github.com/imDazui/Tvlist-awesome-m3u-m3u8) | Curated collection of public M3U / M3U8 live streams |

---

## 🤝 Contributing

Bug reports, feature requests, and stream compatibility reports are welcome via [Issues](https://github.com/hippieZhou/Lumio/issues/new/choose). Pull requests are also appreciated!

---

## ⚠️ Disclaimer

Lumio is strictly a local IPTV / streaming media player client. It **does not include, provide, or host any live streams or copyrighted media content**. Users are solely responsible for importing legal M3U playlists and for their own usage.

---

## 🔒 Privacy Policy

Lumio stores playlists, preferences, and diagnostic logs exclusively on your local device and does not collect or transmit any personal information. See the full [Privacy Policy](docs/PRIVACY_POLICY.en.md) for details.

---

## 📄 License

This project is licensed under the [MIT License](LICENSE).
