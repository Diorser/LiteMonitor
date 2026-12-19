# HardwareServices Architecture Guide

This document describes the module structure, responsibilities, and interactions under `src/System/HardwareServices`.

## 1. Overview

`HardwareServices` is LiteMonitor's hardware telemetry layer. It interfaces with underlying drivers (`LibreHardwareMonitorLib` / PawnIO) and Windows system APIs (`PerformanceCounter`, WMI, battery power status) to collect CPU, GPU, memory, disk, network, battery, and FPS metrics, normalizing them into standardized key-value pairs for the UI and Web Server layers.

## 2. Architecture Diagram

```mermaid
graph TD
    HM[HardwareMonitor] --> HVP[HardwareValueProvider]

    HVP --> SM[SensorMap]
    HVP --> NM[NetworkManager]
    HVP --> DM[DiskManager]
    HVP --> FPS[FpsCounter]
    HVP --> BAT[BatteryService]

    SM --> HR[HardwareRules]
    SM --> Matcher[SensorMatcher]
    SM --> CP[ComponentProcessor]

    NM --> PCM[PerformanceCounterManager]
    DM --> PCM
```

## 3. Component Responsibilities

### 3.1 Core Orchestration & Dispatch

| File | Responsibility |
| :--- | :--- |
| **HardwareMonitor.cs** | *(Parent directory)* Entry point and coordinator of the hardware subsystem. Initializes `Computer`, runs the polling loop (`UpdateAll`), and manages service lifecycles and disposal. |
| **HardwareValueProvider.cs** | **Data Router**. Provides `GetValue(key)` to the UI layer, routing requests to `NetworkManager`, `DiskManager`, `SensorMap`, `BatteryService`, or `FpsCounter` with per-tick and sensor caching. |

### 3.2 Sensor Mapping & Recognition

| File | Responsibility |
| :--- | :--- |
| **SensorMap.cs** | **Mapping Core**. Builds and refreshes the fast lookup dictionary mapping hardware sensors to canonical metric keys (e.g., `CPU.Temp`, `GPU.Load`). |
| **HardwareRules.cs** | **Selection Rules**. Encodes hardware priority rules (e.g., discrete GPU over integrated GPU) and VRAM classification (dedicated vs. shared). |
| **SensorMatcher.cs** | **Sensor Name Matcher**. Translates vendor-specific sensor names (e.g., `"CPU Package"`, `"Tctl/Tdie"`) into canonical metric keys. |
| **FanMapper.cs** | **Fan & Pump Mapper**. Maps CPU fan, liquid cooler pump, and chassis fan sensors, including user overrides. |
| **ComponentProcessor.cs** | **Aggregation**. Computes derived metrics that cannot be mapped 1:1 (e.g., multi-core CPU load averages or peak core temperatures). |

### 3.3 Dedicated Hardware Managers

| File | Responsibility |
| :--- | :--- |
| **NetworkManager.cs** | **Network Manager**. Tracks upload/download throughput, traffic totals, SMB traffic filtering, and NIC auto/manual selection. |
| **DiskManager.cs** | **Disk Manager**. Tracks disk read/write throughput, active time, and temperatures with per-drive filtering. |
| **BatteryService.cs** | **Battery Service**. Handles battery charge percentage, power/current sign normalization (positive when charging, negative when discharging), and voltage. |
| **FpsCounter.cs** | **FPS Service**. Collects real-time frame rate metrics via `LiteMonitorFPS.exe` ETW/PresentMon sessions. |

### 3.4 Infrastructure & Utilities

| File | Responsibility |
| :--- | :--- |
| **PerformanceCounterManager.cs** | **Windows Perf Counters**. Wraps Windows `PerformanceCounter` APIs for fast CPU, memory, disk, and network sampling. |
| **DriverInstaller.cs** | **Driver Manager**. Checks, downloads, verifies, and installs the `PawnIO` kernel driver and `LiteMonitorFPS.exe` helper safely. |
| **HardwareScanner.cs** | **Device Enumerator**. Lists available disks, network adapters, GPUs, fans, and motherboard temperature sensors for Settings dropdowns. |
| **SystemOptimizer.cs** | **Memory Trimmer**. Invokes `EmptyWorkingSet` to clean memory working sets on user request. |

## 4. Key Design Principles

1. **Decoupling**: `SensorMap` delegates hardware prioritization to `HardwareRules` and sensor name matching to `SensorMatcher`.
2. **Priority**: Discrete GPUs and primary system sensors take precedence over secondary/virtual sensors unless explicitly overridden by the user.
3. **Performance**: `HardwareValueProvider` caches resolved sensors and per-tick values, while `NetworkManager` and `DiskManager` prefer low-overhead Windows performance counters when enabled.
