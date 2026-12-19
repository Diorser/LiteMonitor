[中文文档](./README.md) | [Português (BR)](./README.pt-BR.md)

# <img src="./resources/screenshots/logo.png" width="28" style="vertical-align: middle; margin-top: -4px;" /> LiteMonitor

A lightweight, customizable open-source desktop hardware monitor for Windows — track CPU, GPU, memory, disk, network, battery, FPS, and custom plugin metrics in real time.

Supports vertical panel, horizontal bar, Windows taskbar, and web browser display, with theme switching, multilingual UI, transparency, and three-level color alerts in a clean, highly configurable interface.

> 🟢 **Download Latest Release:** [📦 GitHub Releases → LiteMonitor Latest](https://github.com/Diorser/LiteMonitor/releases/latest) / [⏬ Official Download Mirror](https://litemonitor.cn/)

> 🟢 Now supports **Memory Cleanup** and **Custom Plugins** (no coding required) — see the [Plugin Development Guide](./docs/en-US/PLUGIN_DEV_GUIDE.md).

![LiteMonitor Main UI](./resources/screenshots/overview.png)

### 🟢 Horizontal Bar Mode / Taskbar Display
![LiteMonitor Horizontal / Taskbar Display](./resources/screenshots/overview3.png)

---

# 🖥️ System Monitoring Features

| Category | Metrics |
|------|-----------|
| 💻 **Processor (CPU)** | Real-time CPU usage, temperature, clock speed, power draw, voltage, fan, and liquid-cooler pump RPM. |
| 🎮 **Graphics (GPU)** | Displays GPU usage, core temperature, VRAM usage, clock speed, power draw, and fan speed for NVIDIA / AMD / Intel GPUs. |
| 🖥️ **Host (HOST)** | Shows system RAM usage, real-time FPS, disk temperature, motherboard temperature, and case fans for a clear system overview. |
| 🔋 **Battery** | Monitors battery state (charging status, percentage, power draw, current, and voltage). |
| 📀 **Disk** | Tracks disk read and write throughput (KB/s, MB/s) to analyze storage I/O activity, with automatic or manual drive selection. |
| 🌐 **Network** | Displays real-time upload and download speeds (KB/s, MB/s) with lightweight traffic monitoring and auto/manual NIC selection. |
| 📈 **Traffic Statistics** | Records daily, weekly, monthly, quarterly, and yearly upload/download totals to track network usage trends. |
| 🔌 **Plugin System** | Built-in plugins for Crypto, Exchange Rates, GitHub, Proxy Latency, Weather, Stocks, Public IP, Universal JSON API, and more — no programming required. |
| 🔧 **Hardware Sensors** | Inspect and search all raw system hardware sensors in the Hardware Info tree view. |

> 💡 LiteMonitor is actively evolving. Have a feature request or found a bug? Open an issue on [GitHub Issues](https://github.com/Diorser/LiteMonitor/issues)!

---

### 🟢 Network Speed Test
![LiteMonitor Network Speed Test](./resources/screenshots/overview4.png) 👉 ![LiteMonitor Context Menu](./resources/screenshots/overview5.jpg)

### 🟢 Monitor History
![LiteMonitor Monitor History](./resources/screenshots/overview9.png)

### 🟢 Traffic History & Theme Editor
![LiteMonitor Traffic History](./resources/screenshots/overview7.png)

### 🟢 Web Display
![LiteMonitor Web Display](./resources/screenshots/web.png)

---

# Product Features

| Feature | Description |
|---|---|
| 🎨 **Custom Themes** | Define colors, fonts, spacing, and corner radius via JSON or the built-in Theme Editor (Theme System v2). |
| 🟥🟨🟩 **Three-Level Color Alerts** | Bars and values change color automatically based on thresholds, with independent rules for CPU/GPU/RAM vs. network/disk/traffic. |
| 🌍 **Multilingual UI** | Built-in multilingual support (including `en-US`, `pt-BR`, `zh-CN`, `zh-TW`, `ja`, `ko`, `fr`, `de`, `es`, `ru`); menus, labels, and UI refresh instantly. |
| 📊 **Monitor Item Manager** | Show/hide, reorder, rename, or customize units independently for Main Panel and Taskbar/Horizontal modes. |
| 🧮 **Horizontal Bar Mode** | Compact horizontal layout with dynamic column widths, smart unit formatting, single-line or two-line display, and auto panel sizing. |
| 📏 **Adjustable Panel Width** | Resize the panel width on the fly; layout reflows automatically. |
| 🔠 **UI Scaling (DPI + UIScale)** | Adaptive high-DPI plus user-defined scaling keeps layout and typography crisp at any scale. |
| 🎞️ **Smooth Animations** | Interpolates numeric transitions to reduce visual jitter, with configurable animation speed. |
| 🪟 **Window & Visual Controls** | Rounded corners, adjustable opacity, always-on-top, and crisp text rendering. |
| 🧭 **Auto-Hide at Screen Edge** | Automatically docks and hides along screen edges and expands on hover across multi-monitor setups. |
| 🧲 **Snap to Screen** | Prevents dragging the window outside the visible working area. |
| 👆 **Click-Through Mode** | Lets mouse clicks pass directly through the overlay to windows underneath. |
| 🎨 **Instant Theme & Language Switching** | Switch themes or languages without restarting the application. |
| 🔍 **Smart Value Formatting** | Automatic unit conversion and adaptive decimals; horizontal/taskbar mode omits `/s` and rounds values ≥ 100 cleanly. |
| 🔄 **Auto Update Check** | Silent background check at startup with manual check dialog and multi-mirror download acceleration. |
| 🚀 **Launch at Startup** | Uses Windows Task Scheduler for reliable elevated startup without UAC prompts. |
| 📂 **Portable JSON Config** | All preferences are stored in `settings.json` for easy backup and migration. |

---

## 📦 Installation & Usage

1. Download the latest archive from [GitHub Releases](https://github.com/Diorser/LiteMonitor/releases/latest)
2. Extract the folder and run `LiteMonitor.exe`
3. LiteMonitor automatically detects your system UI language (`en-US`, `pt-BR`, `zh-CN`, etc.) on first launch

---

## 🌐 Multilingual Support

Language files live in `/resources/lang/`:

| Language | Code / File |
|---|---|
| English (United States) | `en.json` |
| Português (Brasil) | `pt-br.json` |
| Chinese (Simplified) | `zh.json` |
| Chinese (Traditional) | `zh-tw.json` |
| Japanese | `ja.json` |
| Korean | `ko.json` |
| French | `fr.json` |
| German | `de.json` |
| Spanish | `es.json` |
| Russian | `ru.json` |

---

## 🎨 Theme System

Theme files are stored under `/resources/themes/` as JSON files.

Example:
```json
{
  "name": "DarkFlat_Classic",
  "layout": { "rowHeight": 40, "cornerRadius": 10 },
  "color": {
    "background": "#202225",
    "textPrimary": "#EAEAEA",
    "barLow": "#00C853"
  }
}
```

> ✨ **Theme System v2 Highlights:**
> - Cleaner, unified layout schema
> - Independent scaling for layout geometry vs. typography
> - Automatic `Theme.Scale` handling across DPI levels
> - Built-in live Theme Editor with instant preview

---

## ⚙️ Configuration File (`settings.json`)

| Field | Description |
|------|------|
| `Skin` | Active theme name |
| `PanelWidth` | Panel width (applies across modes) |
| `UIScale` | User interface scale multiplier |
| `Opacity` | Window opacity (`0.1` ~ `1.0`) |
| `Language` | Active language code (`en`, `pt-br`, `zh`, etc.; empty = auto-detect) |
| `TopMost` | Keep window always on top |
| `AutoStart` | Launch automatically at Windows startup |
| `AutoHide` | Auto-hide when docked to screen edges |
| `ClampToScreen` | Keep window inside screen bounds when dragging |
| `ClickThrough` | Pass mouse input through the overlay |
| `RefreshMs` | Polling/refresh interval in milliseconds |
| `AnimationSpeed` | Smooth value animation factor |
| `HorizontalMode` | Horizontal bar mode vs. vertical panel mode |
| `PreferredNetwork` | Preferred network adapter (empty = auto) |
| `PreferredDisk` | Preferred storage drive (empty = auto) |
| `MonitorItems` | Per-metric visibility, sorting, custom labels, and custom units |

---

## 📚 Documentation

- [Plugin Development Guide (en-US)](./docs/en-US/PLUGIN_DEV_GUIDE.md)
- [Settings Module Developer Guide (en-US)](./docs/en-US/SETTINGS_DEV_GUIDE.md)
- [Hardware Services Architecture (en-US)](./docs/en-US/HARDWARE_ARCHITECTURE.md)
- [Release Notes v1.3.7 (en-US)](./docs/en-US/CHANGELOG-1.3.7.md)

---

## 🧩 Architecture Overview

| File | Responsibility |
|------|------|
| `MainForm_Transparent.cs` | Main overlay window, dragging, tray menu integration, auto-hide, opacity, and position persistence |
| `UIController.cs` | Theme loading, DPI/UIScale scaling, layout rebuilds, rendering coordination, and polling loop |
| `UIRenderer.cs` | Vertical panel renderer (group cards, progress bars, headers) |
| `HorizontalRenderer.cs` | Horizontal bar renderer (two-line/single-line layout, compact labels & values) |
| `UILayout.cs` | Dynamic vertical panel layout calculator |
| `HorizontalLayout.cs` | Column width and total bar width calculator |
| `ThemeManager.cs` | Theme loader, color parser, and font builder |
| `LanguageManager.cs` | Multilingual loader, culture resolution, and flattened key lookup |
| `HardwareMonitor.cs` | Collects CPU/GPU/RAM/Disk/Network/Battery/FPS metrics with smart device auto-selection |
| `AutoStart.cs` | Manages Windows Task Scheduler startup task |
| `UpdateChecker.cs` | Multi-mirror release checking and updater pre-staging |
| `AboutForm.cs` | About dialog |

---

## 🛠️ Build Instructions

### Requirements
- Windows 10 / 11
- .NET 8 SDK
- Visual Studio 2022 or JetBrains Rider

### Build Command
```bash
git clone https://github.com/Diorser/LiteMonitor.git
cd LiteMonitor
dotnet build -c Release
```

Output executable:
```text
bin/Release/net8.0-windows/LiteMonitor.exe
```

---

## 📄 License
Released under the **MIT License** — free to use, modify, and distribute.

---

## 📬 Contact
**Author:** Diorser  
**Repository:** [https://github.com/Diorser/LiteMonitor](https://github.com/Diorser/LiteMonitor)

<!-- SEO Keywords: Windows hardware monitor, system monitor, desktop performance widget, traffic monitor alternative, CPU GPU temperature monitor, open-source hardware monitor, lightweight system widget, memory and network usage tracker -->
