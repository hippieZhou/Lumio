<div align="center">

<img src="assets/AppIcon.png" alt="Lumio Logo" width="96" height="96" />

# Lumio · 映流

**光影流动，桌面上的纯净电视剧场。**

一款基于 **WinUI 3**、**.NET** 与 **LibVLCSharp** 打造的现代化 Windows 11 沉浸式 IPTV 桌面播放器。

简体中文 | [English](README.en.md)

[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![Platform](https://img.shields.io/badge/Platform-Windows%2010%2F11%20(x64%20%7C%20x86%20%7C%20arm64)-0078D4?logo=windows)](https://github.com/hippieZhou/Lumio)
[![UI](https://img.shields.io/badge/UI-WinUI%203%20%7C%20Fluent%20Design-6366F1)](https://github.com/microsoft/WindowsAppSDK)
[![Engine](https://img.shields.io/badge/Engine-LibVLCSharp-FF8800)](https://github.com/videolan/libvlcsharp)

<br />
<br />

<a href="https://apps.microsoft.com/detail/9P391697N3N6?hl=zh-cn&gl=CN">
  <img src="https://img.shields.io/badge/Microsoft%20Store-%E7%AB%8B%E5%8D%B3%E4%B8%8B%E8%BD%BD-0078D4?style=for-the-badge&logo=microsoftstore&logoColor=white" alt="从 Microsoft Store 获取 Lumio Player" height="40" />
</a>

</div>

---

## ✨ 界面预览

<div align="center">
  <img src="assets/Home-zh-Hans.png" alt="Lumio 主界面" width="100%" />
</div>

---

## 🚀 核心特性

- **沉浸剧场体验（Active Theater）**
  - 三层 Z-Index 悬浮架构：无边框满窗视频渲染画布 + 左侧毛玻璃（`BackdropBlurBrush`）频道抽屉 + 底部悬浮胶囊控制栏。
  - 鼠标静置 3 秒后自动隐藏悬浮控制层与光标，悬停在抽屉或控制栏上时自动常驻。
  - 完整适配 **浅色（Light）** 与 **深色（Dark）** 主题，以及 **简体中文 / English** 双语切换。
- **订阅源管理与本地持久化**
  - 支持导入远程 M3U / M3U8 订阅链接及本地 M3U 文件，解析后统一持久化至本地 SQLite 数据库（EF Core）。
  - 同名频道自动合并为多线路选项，支持一键刷新同步订阅源与记住上次播放频道。
- **智能分类、EPG 与测速**
  - 依据 M3U 分组与频道名称自动识别多语言智能分类（央视、卫视、体育、影视、新闻、纪录片、少儿、音乐、4K HDR、最近观看、收藏等）。
  - 自动解析 M3U 中的 `url-tvg` / `x-tvg-url`（支持 `.xml` / `.xml.gz` XMLTV EPG），展示当前播放节目与进度条。
  - 后台并发频道延迟探测（HTTP TTFB + TCP 握手回退）与缓存，支持多线路延迟对比与手动一键重测。
- **LibVLC 高性能播放与画质增强**
  - 内置 `VideoLAN.LibVLC.Windows` 与 Direct3D 11 硬件解码加速（`d3d11va`）。
  - 支持配置去交错模式（关闭 / 自动 / Yadif 2x）、画质锐化滤镜（4K 流自动保护跳过以防掉帧）、直播缓冲策略（极速切台 / 均衡 / 弱网抗抖）、断流自动重连、自定义 `User-Agent` 以及音量动态范围压缩均衡。
  - 支持多画面填充模式、**全屏**、**画中画（CompactOverlay）** 与 **窗口置顶**。
- **大列表流畅交互**
  - 频道构建、分类过滤与搜索均在后台线程异步完成，配合 `ListView` 虚拟化、`x:Phase` 分阶段渲染与 `Shimmer` 加载骨架屏，在数千频道下依然保持顺滑响应。

---

## ⌨️ 快捷键

| 快捷键 / 手势 | 功能 |
| :--- | :--- |
| `Ctrl + F` | 打开抽屉并聚焦频道搜索框 |
| `Space` | 播放 / 暂停 |
| `↑` / `↓` | 切换上一台 / 下一台频道 |
| `Esc` | 退出全屏或画中画模式 |
| 双击视频画面 | 切换全屏模式 |
| 视频画面滚轮 | 调节音量（±5%） |

---

## 📦 本地构建与运行

### 环境要求

- Windows 10 (1809 / Build 17763) 或 Windows 11
- [.NET SDK](https://dotnet.microsoft.com/download)（与 `Lumio.WinUI.csproj` 目标版本匹配）
- Visual Studio 2022 / 2026（需安装 **Windows 应用开发** 与 **.NET 桌面开发** 工作负载）

### 构建步骤

```bash
# 1. 克隆仓库
git clone https://github.com/hippieZhou/Lumio.git
cd Lumio

# 2. 还原并构建 WinUI 桌面端 (x64)
dotnet build src/Lumio.WinUI/Lumio.WinUI.csproj -c Debug -p:Platform=x64
```

也可以直接使用 Visual Studio 打开 `src/Lumio.slnx`，将 `Lumio.WinUI` 设为启动项目并选择 `x64`（或 `arm64` / `x86`）平台运行。

---

## 📺 IPTV 开源仓库列表

> 以下列表仅收录公开的第三方开源 IPTV 聚合仓库以供参考，仓库内容由各自维护者负责，请遵守当地法律法规。

| 仓库名称 | 地址 | 说明 |
| :--- | :--- | :--- |
| **Collect-IPTV** | [zilong7728/Collect-IPTV](https://github.com/zilong7728/Collect-IPTV) | 公开收集整理的 IPTV 直播源聚合仓库 |
| **vbskycn/iptv** | [vbskycn/iptv](https://github.com/vbskycn/iptv) | IPv4 / IPv6 电视直播源与 M3U 订阅维护仓库 |
| **Tvlist-awesome-m3u-m3u8** | [imDazui/Tvlist-awesome-m3u-m3u8](https://github.com/imDazui/Tvlist-awesome-m3u-m3u8) | 国内外公开 M3U / M3U8 直播源合集 |

---

## 🤝 参与贡献

欢迎通过 [Issues](https://github.com/hippieZhou/Lumio/issues/new/choose) 提交 Bug 反馈、功能建议或直播流兼容性报告，也欢迎直接提交 Pull Request！

---

## ⚠️ 免责声明

Lumio（映流）仅作为本地 IPTV / 流媒体播放客户端工具，**不内置、不提供、也不托管任何直播源或受版权保护的媒体内容**。用户需自行导入合法合规的 M3U 订阅源并对其使用行为负责。

---

## 🔒 隐私策略

Lumio（映流）仅在您的本地设备保存订阅源、偏好设置与运行日志，不收集或上传任何个人身份信息。详情请参阅 [隐私策略](docs/PRIVACY_POLICY.md)。

---

## 📄 开源协议

本项目基于 [MIT License](LICENSE) 开源。
