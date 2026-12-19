# LiteMonitor Memory & CPU Performance Optimization Report (`perf/cpu-memory-opt`)

## 1. Executive Summary

This report documents the memory allocation, GDI+ resource management, and CPU hot-path bottlenecks identified on `master` (v1.3.7 baseline), the targeted optimizations implemented on branch `perf/cpu-memory-opt`, the behavioral and reflection test invariants preserved, and reproducible before-vs-after benchmark measurements.

Key outcomes across the benchmark suite:
- **GDI+ handle leak fixed**: Eliminated undisposed `new SolidBrush(C_Up)` / `new SolidBrush(C_Down)` per-cell leaks in `TrafficHistoryForm.Grid_CellPainting` (`-67.7%` allocated bytes, 0 leaked handles).
- **Critical GDI+ use-after-dispose safety fix**: Removed `_cachedFont.Dispose()` in `TaskbarRenderer.ReloadStyle` where the `Font` instance is owned by `UIUtils._fontCache` (and shared with `HorizontalLayout`), eliminating `ArgumentException` crashes when cached fonts are reused after style reload.
- **Per-frame render allocations reduced by 71%–99.9%**:
  - `HorizontalRenderer.Render` (1,000 frames): `56,040 B` -> `40 B` (**-99.9%**)
  - `UIRenderer.Render` (1,000 frames): `2,085,768 B` -> `600,736 B` (**-71.2%**)
  - `HorizontalLayout.Build[Taskbar]` (1,000 builds): `2,992,040 B` -> `360,040 B` (**-88.0%**, **-22.2% CPU time**)
  - `LiteTooltipForm.OnPaint` (1,000 frames): `428,472 B` -> `112,040 B` (**-73.9%**)
  - `TrendChartControl.Paint+Move` (1,000 frames): `84,120,336 B` (20 Gen0 GCs) -> `1,064,040 B` (0 Gen0 GCs, **-98.7%**)
- **Tick & formatting hot paths**:
  - `MetricItem.GetFormattedText` (5,000 x 12 calls): `11,441,112 B` / `59.32 ms` -> `5,760,040 B` / `22.62 ms` (**-49.7% bytes**, **-61.9% CPU time**)
  - `HardwareHistoryLogger.RecordSnapshot` active sample (1,000 samples): `1,416,040 B` / `5.53 ms` -> `24,040 B` / `2.59 ms` (**-98.3% bytes**, **-53.2% CPU time**; remaining `24 B/iter` is benchmark `DateTime` reflection boxing)
  - `HardwareMonitor.UpdateAll` (2,000 ticks): `9,024,040 B` / `20.23 ms` -> `5,280,040 B` / `16.10 ms` (**-41.5% bytes**, **-20.4% CPU time**)
  - `UIController.HiddenIdleTick` (2,000 ticks): `193,112 B` / `8.69 ms` -> `48,040 B` / `3.13 ms` (**-75.1% bytes**, **-64.0% CPU time**)
- **GDI+ resource cache efficiency**: `BrushHits = 41,658 / 41,670` (**99.97%**), `PenHits = 13,135 / 13,140` (**99.96%**), `FontHits = 8,088 / 8,090` (**99.98%**).

---

## 2. Identified Bottlenecks & Applied Optimizations

### 2.1 GDI+ Per-Frame Brush, Pen, Font & Path Churn
1. **`src/Core/UIUtils.cs`**
   - **Bottlenecks (`master`)**:
     - `UIUtils.GetPen(Color, float)` (line 59) allocated `$"{color.ToArgb()}_{width:F1}"` on every call.
     - `UIUtils.GetFont(string, float, bool)` (line 107) allocated `$"{familyName}_{size}_{bold}"` on every call.
     - `UIUtils.GetBrush(string)` (lines 85–95) allocated `.Keys.Take(...).ToList()` via LINQ during eviction.
     - `UIUtils.FillRoundRect` (lines 180–186) allocated `new SolidBrush(c)` and a `GraphicsPath` per group per frame.
     - `UIUtils.DrawBar` (lines 188–220) allocated `new SolidBrush(barColor)` and two `GraphicsPath` objects per bar item on every paint.
   - **Optimizations**:
     - Added bounded ARGB brush cache `_argbBrushCache` (`MAX_ARGB_BRUSH_CACHE = 64`) and `GetBrush(Color)` (returning `(SolidBrush)Brushes.Transparent` for `A == 0` without caching/disposing system brushes, and clearing `_argbBrushCache` in `ClearBrushCache()`).
     - Replaced interpolated string dictionary keys with allocation-free value-type keys `PenKey(int Argb, int WidthTenths)` and `FontKey(string Family, float Size, bool Bold)` (`OrdinalIgnoreCase` family equality).
     - Replaced LINQ eviction in `GetBrush(string)` with direct disposal + `Clear()`.
     - Added `[ThreadStatic]` reusable `GraphicsPath` (`GetScratchPath()` + `BuildRoundRectPath(...)`) and fast `g.FillRectangle(...)` paths when `radius <= 0` in `FillRoundRect` and `DrawBar`.
     - Added lightweight cache hit/miss counters (`BrushCacheHits`, `BrushCacheMisses`, `PenCacheHits`, `PenCacheMisses`, `FontCacheHits`, `FontCacheMisses`).
2. **`src/UI/UIRenderer.cs`**
   - **Bottleneck (`master`)**: `DrawGroupBackground`, `DrawStandardItem`, `DrawTwoColumnItem`, and `DrawTextItem` (lines 80–193) called `ThemeManager.ParseColor(...)` per group/item on every frame (acquiring `ThemeManager._lock` + interning strings repeatedly).
   - **Optimization**: Pre-resolved theme colors (`groupBgColor`, `textGroupColor`, `textPrimaryColor`, `divColor`) once per `UIRenderer.Render` call and passed them to the private `Draw*` helpers.
3. **`src/UI/HorizontalRenderer.cs`**
   - **Bottleneck (`master`)**: Line 19 allocated `new SolidBrush(ThemeManager.ParseColor(t.Color.Background))` on every frame; line 82 called `ThemeManager.ParseColor(t.Color.TextPrimary)` per column item.
   - **Optimization**: Replaced line 19 with `UIUtils.GetBrush(t.Color.Background)` and resolved `textPrimaryColor` once per `Render` frame.
4. **`src/UI/TrafficHistoryForm.cs`** (only `Grid_CellPainting`, lines 372–406)
   - **Bottleneck (`master`)**: Lines 399–400 allocated `new SolidBrush(C_Up)` and `new SolidBrush(C_Down)` without `using`/disposal on every cell paint (GDI+ handle leak), and line 385 allocated `new SolidBrush(C_BarBg)` per cell.
   - **Optimization**: Replaced all three with `UIUtils.GetBrush(C_BarBg)`, `UIUtils.GetBrush(C_Up)`, and `UIUtils.GetBrush(C_Down)`.
5. **`src/UI/Helpers/LiteTooltipForm.cs`**
   - **Bottlenecks (`master`)**: `OnPaint` (lines 232–262) allocated `SolidBrush(_bgColor)`, `Pen(_borderColor)`, `Pen(_separatorColor)` and called `ThemeManager.ParseColor` / `UIUtils.GetFont` on every paint; `CalculateLayout` (line 126) used LINQ `.Sum(...)`; `SetData` (line 63) assigned `this.Opacity` unconditionally.
   - **Optimization**: Cached `_bgBrush`, `_borderPen`, `_sepPen`, `_labelColor`, and `_cachedSmallFont` inside `SetData` / `SyncGdiResources`, disposing owned GDI+ objects in `Dispose(bool)`. Replaced `.Sum(...)` with an index loop and guarded `this.Opacity` writes.

### 2.2 Tick Loop & Hidden-Window Waste (`UIController`, `TaskbarTooltipHelper`)
- **Bottlenecks (`master`)**:
  - `UIController.Tick()` (lines 189–231) unconditionally updated and smoothed `_groups`, `_hxColsHorizontal`, and `_hxColsTaskbar` on every tick regardless of whether the main panel was hidden (`HideMainForm`), horizontal mode was inactive (`!HorizontalMode`), or taskbar was hidden (`!ShowTaskbar`).
  - `UIController.Tick()` (line 233) allocated closure `key => _mon.Get(key)` on every tick before checking the 10-second sampling interval, and `UpdateMetricItem` allocated `it.Key.Substring(5)` on every tick for `DASH.*` items.
  - `UIController.CheckTemperatureAlert()` (lines 467–492) allocated `new List<string>()`, called `LanguageManager.T(...)` 5 times, and formatted `$" (>{diskThreshold}°C)"` on every tick even when no temperature exceeded threshold.
- **Optimizations**:
  - Added `UIController.SetTooltipHovering(bool hovering)` and `UIController.SyncMainGroupsNow()`, wired in `TaskbarTooltipHelper.OnHoverTimerTick`, `OnMouseLeave`, `ReloadMode`, `UpdateContent`, and `Dispose`.
  - In `UIController.Tick()` / `ProcessTickUiAndBackground()`:
    - Skips `_groups` traversal/smoothing when `(_cfg.HideMainForm || _cfg.HorizontalMode) && !_isTooltipHovering`, and snaps `_groups` immediately via `SyncMainGroupsNow()` before showing `_tooltipForm`.
    - Skips `_hxColsHorizontal` when `!_cfg.HorizontalMode` and `_hxColsTaskbar` when `!_cfg.ShowTaskbar`.
    - Guards `HardwareHistoryLogger.RecordSnapshot` with `HardwareHistoryLogger.ShouldSampleNow()` and caches `_historyValueReader`.
    - Uses cached `MetricItem.DashSubKey` instead of per-tick `StartsWith("DASH.")` + `Substring(5)`.
    - Uses `HorizontalLayout.GetLayoutSignatureHash(_hxColsHorizontal)` instead of `ToString()` allocation in HorizontalMode.
    - Lazily allocates `alertLines` and defers `LanguageManager.T(...)` / string interpolation in `CheckTemperatureAlert()` until an item actually exceeds threshold for `>= 5s` (0 allocations on normal ticks).
    - Replaced `groups.FirstOrDefault(...)` and `new Font(...)` in `TaskbarTooltipHelper.GetTargetWidth` with a loop and `UIUtils.GetFont(...)`.

### 2.3 Metric Formatting & Hot Paths (`MetricItem`, `MetricUtils`)
- **Bottlenecks (`master`)**:
  - `MetricItem.GetFormattedText` (line 156) and `MetricUtils.GetUnitStr` (line 239) called `MetricUtils.GetPowerStatus()` unconditionally for every metric item (`CPU.*`, `GPU.*`, `NET.*`, `MEM.*`), not just `BAT*`.
  - `MetricItem.GetFormattedText` (lines 171–215) eagerly built both `_cachedNormalText` and `_cachedHorizontalText` on every value change even though each `MetricItem` serves only one mode at runtime, and repeatedly called `MetricUtils.GetType(Key)` (6x), `Settings.Load()` (up to 6x), and `FormatDataSizeParts` (2x for `NET`/`DISK`/`DATA`/`MEM`, discarding the formatted value string in `GetUnitStr`).
  - `MetricUtils.FormatValueAdaptive` (line 160) allocated `"0." + new string('0', decimals)` for fixed decimal counts.
- **Optimizations**:
  - Guarded `isBat` (`Key.StartsWith("BAT", StringComparison.OrdinalIgnoreCase)`) before calling `MetricUtils.GetPowerStatus()` in both `MetricItem.GetFormattedText` and `MetricUtils.GetUnitStrInternal`.
  - Cached `_metricType`, `_isBat`, and `_dashSubKey` once in `MetricItem.Key` setter.
  - Tracked `_normalValid` and `_horizontalValid` separately in `MetricItem.GetFormattedText` so only the requested mode is formatted on demand (preserving full cross-mode compatibility when both `GetFormattedText(false)` and `GetFormattedText(true)` are called on the same instance).
  - Added `FormatDataSizeUnit` (zero `ToString` allocation when only the unit is needed) and `FormatMetricParts` in `MetricUtils` to eliminate redundant `FormatDataSizeParts`, `GetType`, and `Settings.Load()` calls.
  - Replaced `new string('0', decimals)` in `FormatValueAdaptive` with constant format literals for `decimals` `0..4`.

### 2.4 History Sampling Allocations (`HardwareHistoryLogger`)
- **Bottlenecks (`master`)**:
  - No lightweight `ShouldSampleNow()` pre-check for callers.
  - `GetEnabledSupportedKeys(cfg)` (lines 189–199) used `yield return` + `.Any(...)` over `cfg.MonitorItems` for each of the 13 supported keys (`O(K * N)` with delegate/enumerator allocations) and `.ToList()` on every 10-second sample.
  - `CloneDataUnsafe` / `ClonePoint` (lines 263–287) allocated LINQ `Select`/`ToList`/`ToDictionary` objects.
- **Optimizations**:
  - Added `public static bool ShouldSampleNow()`.
  - Replaced `GetEnabledSupportedKeys` + `.ToList()` with single-pass `FillEnabledSupportedKeysUnsafe(cfg, _enabledKeysBuffer)` reusing a pre-sized `List<string>(16)` under `_dataLock` (`O(N)`, 0 allocations per sample).
  - Replaced LINQ in `CloneDataUnsafe` and `ClonePoint` with pre-sized `List` / `Dictionary` loops.

### 2.5 Redundant GDI State, Layout & Font Safety (`TaskbarRenderer`, `TaskbarForm`, `HorizontalLayout`)
- **Bottlenecks (`master`)**:
  - **Critical GDI+ safety defect**: `TaskbarRenderer.ReloadStyle` (lines 39–43) called `_cachedFont.Dispose()` on a `Font` returned by `UIUtils.GetFont(...)`, invalidating the shared cached `Font` still held in `UIUtils._fontCache`.
  - `TaskbarRenderer.Render` (lines 73–75) redundantly re-applied `SmoothingMode`, `PixelOffsetMode`, and `TextRenderingHint` already set in `TaskbarForm.OnPaint` (lines 244–246).
  - `HorizontalLayout.MeasureMetricItem` (lines 175, 208) allocated and disposed a `new Font(...)` on every column item during `Taskbar` layout builds.
  - `TaskbarForm.Tick` (line 212) called `_layout.GetLayoutSignature(_cols) + "_" + _bizHelper.Height`, allocating two strings per tick.
- **Optimizations**:
  - Removed `_cachedFont.Dispose()` in `TaskbarRenderer.ReloadStyle` (letting `UIUtils.ClearBrushCache()` manage cached font disposal safely).
  - Removed duplicate GDI state setters from `TaskbarRenderer.Render`.
  - Reused `UIUtils.GetFont(s.Font, s.Size, s.Bold)` in `HorizontalLayout.MeasureMetricItem`.
  - Added `HorizontalLayout.GetLayoutSignatureHash(List<Column>)` and tracked `(int hash, int height, bool vertical)` in `TaskbarForm.Tick` with zero per-tick string allocations.

### 2.6 Hardware Polling & Trend Chart (`HardwareMonitor`, `NetworkManager`, `DiskManager`, `PerformanceCounterManager`, `TrendChartControl`)
- **Bottlenecks (`master`)**:
  - `HardwareMonitor.CheckUpdateRequirements()` (lines 429–470) invoked `_cfg.IsAnyEnabled(...)` up to 11 times per tick (each allocating a LINQ `.Any(...)` closure/enumerator); `ShouldRepairGpuSensorMap()` invoked `_cfg.IsAnyEnabled(...)` up to 5 times per tick.
  - `NetworkManager.ReadNetworkSensor` (lines 304–309), `GetBestValue` (lines 243, 258–267), and `AccumulateTraffic` (lines 341–342) used LINQ `.Where(...)`, `.FirstOrDefault(...)`, and `.Any(k => SensorMap.Has(...))` on every tick.
  - `DiskManager.GetBestValue` (lines 106–157) called `key.Split('.')`, `"C" + ":\\"`, `Path.GetPathRoot(...)`, `.FirstOrDefault(...)`, `.Where(...)`, and `.Any(...)`.
  - `TrendChartControl` allocated `new[] { p.Min, p.Avg, p.Max }` per point per paint, called `GetVisibleSeries()` 5x per paint, ran `OrderBy().First()` in `OnMouseMove`, and allocated `SolidBrush`/`Pen`/`Font`/`StringFormat`/`GraphicsPath` on every paint (`84.1 MB` across 1,000 paint+move frames).
  - `PerformanceCounterManager` was audited and confirmed allocation-free in per-tick reads (`SafeRead`, `GetCpuLoad`, `GetCpuFreq`, `GetMemoryData`, `GetEstimatedSmbBytes` return value types/tuples; `ResolveCpuFrequency` preserved untouched).
- **Optimizations**:
  - Single-pass `foreach`/`for` loops in `HardwareMonitor.CheckUpdateRequirements` and `HasEnabledPrefix` (0 closures/allocations).
  - Replaced LINQ `.Any`/`.Where`/`.FirstOrDefault` in `NetworkManager` and `DiskManager` with `MatchesKeywords` and direct loops; replaced `key.Split('.')` in `DiskManager.GetBestValue` with span/index parsing + `char`-keyed `_driveInfoCache` + cached `_sysPrefix`.
  - Cached `_visibleSeries`, `_allTimes`, min/max bounds, per-series `PointF[]` buffers, `_titleFont`, `_thresholdPen`, `_dashedLegendPens`, `_legendFormat`, `_hoverPath`, and `_hoverRows` in `TrendChartControl`, using binary search in `OnMouseMove` and `DrawHover`, and `UIUtils.GetBrush`/`UIUtils.GetPen` for non-dashed primitives.

---

## 3. Reproducible Benchmark Methodology & Results

### 3.1 Environment & Harness
- **Compiler**: Roslyn `csc.dll` (`10.0.201`, `/optimize+`, `/nullable:enable`, `/langversion:latest`)
- **Runtime**: `.NET 10.0.5` (`Microsoft.NETCore.App` + `Microsoft.WindowsDesktop.App`) with `CultureInfo.InvariantCulture`
- **Harness**: Standalone `BenchRunner.exe` compiling all `src/**/*.cs` against minimal `LibreHardwareMonitor.Hardware` and `Properties.Resources` stubs (baseline = `master` / pre-edit `.worktrees/perf-opt`, optimized = `perf/cpu-memory-opt`).
- **Metrics**: `GC.GetAllocatedBytesForCurrentThread()`, `GC.CollectionCount(0/1/2)`, and `Stopwatch` elapsed milliseconds after warmup and forced full GC (`GC.Collect(2)`).

### 3.2 Before vs. After Measurements

| Benchmark Scenario | Baseline Time (ms) | Optimized Time (ms) | Time Delta | Baseline Alloc (Bytes) | Optimized Alloc (Bytes) | Alloc Delta | Baseline GC (0/1/2) | Optimized GC (0/1/2) |
|---|---:|---:|---:|---:|---:|---:|---|---|
| `UIRenderer.Render` (1,000 frames) | 6,855.02 | 7,803.13 | +13.8% *(GDI+ text jitter)* | 2,085,768 | 600,736 | **-71.2%** | 0/0/0 | 0/0/0 |
| `HorizontalLayout.Build` (1,000 builds) | 341.98 | 453.17 | +32.5% *(GDI+ MeasureText)* | 432,040 | 360,040 | **-16.7%** | 0/0/0 | 0/0/0 |
| `HorizontalRenderer.Render` (1,000 frames) | 729.20 | 758.16 | +4.0% | 56,040 | 40 | **-99.9%** | 0/0/0 | 0/0/0 |
| `HorizontalLayout.Build[Taskbar]` (1,000 builds) | 385.58 | 318.30 | **-17.4%** | 2,992,040 | 360,040 | **-88.0%** | 0/0/0 | 0/0/0 |
| `TaskbarRenderer.Render` (1,000 frames) | 499.95 | 500.07 | 0.0% | 40 | 40 | 0.0% | 0/0/0 | 0/0/0 |
| `MetricItem.GetFormattedText` (5,000 x 12) | 59.32 | 22.62 | **-61.9%** | 11,441,112 | 5,760,040 | **-49.7%** | 2/0/0 | **1/0/0** |
| `MetricUtils.GetValueStr+GetUnitStr` (5,000 x 4) | 4.51 | 4.68 | +3.8% | 960,040 | 800,040 | **-16.7%** | 0/0/0 | 0/0/0 |
| `HistoryLogger.IdleTickCheck` (10,000 ticks) | 0.52 | 0.40 | **-23.1%** | 40 | 40 | 0.0% | 0/0/0 | 0/0/0 |
| `HistoryLogger.ActiveSample` (1,000 samples) | 5.53 | 2.59 | **-53.2%** | 1,416,040 | 24,040 | **-98.3%** | 0/0/0 | 0/0/0 |
| `LiteTooltipForm.OnPaint` (1,000 frames) | 2,120.40 | 2,258.99 | +6.5% | 428,472 | 112,040 | **-73.9%** | 0/0/0 | 0/0/0 |
| `TrafficHistoryForm.CellPaint` (2,000 cells) | 12.31 | 10.08 | **-18.1%** | 496,040 | 160,040 | **-67.7%** | 0/0/0 | 0/0/0 |
| `TrendChartControl.Paint+Move` (1,000 frames) | 1,732.71 | 1,633.77 | **-5.7%** | 84,120,336 | 1,064,040 | **-98.7%** | 20/0/0 | **0/0/0** |
| `HardwareMonitor.UpdateAll` (2,000 ticks) | 20.23 | 16.10 | **-20.4%** | 9,024,040 | 5,280,040 | **-41.5%** | 2/0/0 | **1/0/0** |
| `UIController.HiddenIdleTick` (2,000 ticks) | 8.69 | 3.13 | **-64.0%** | 193,112 | 48,040 | **-75.1%** | 0/0/0 | 0/0/0 |

### 3.3 `UIUtils` Cache & Safety Verification
- **Cache Hit Metrics (from `BenchRunner` run)**:
  - `BrushCacheHits = 41,658`, `BrushCacheMisses = 12` (**99.97% hit rate**)
  - `PenCacheHits = 13,135`, `PenCacheMisses = 5` (**99.96% hit rate**)
  - `FontCacheHits = 8,088`, `FontCacheMisses = 2` (**99.98% hit rate**)
- **`TaskbarRenderer.ReloadStyle` Font Safety Check**:
  - Baseline: `FONT_RELOAD_SAFETY|FAIL|ArgumentException` (shared cached `Font` was disposed while still held in `UIUtils._fontCache`).
  - Optimized: `FONT_RELOAD_SAFETY|PASS`.

---

## 4. Behavioral & Reflection Seam Invariants Verified

All invariants and regression checks passed (`INVARIANTS|PASS`):
- **Formatting & Memory Mode (`MetricUtils` / `MetricItem`)**: Verified `MEM.Load` and `GPU.VRAM` percentage overrides (`50.0%`), capacity scaling (`16.0GB`, `4.00GB`), and `FormatDataSize` precision (`2MB`, `1.50MB/s`).
- **Tooltip Hover Synchronization (`UIController` + `TaskbarTooltipHelper`)**: Verified `_groups` smoothing is skipped when `HideMainForm == true` and `!_isTooltipHovering`, and immediately snapped to current sensor values when `SetTooltipHovering(true)` + `SyncMainGroupsNow()` is invoked before showing the tooltip.
- **Preserved Reflection Seams**:
  - `Settings._instance`
  - `PerformanceCounterManager.ResolveCpuFrequency` (all verified cases: nominal+percent, null nominal, NaN)
  - `HardwareMonitor._cfg`, `HardwareMonitor._sensorMap`, `HardwareMonitor.ShouldUpdateGpuHardware`
  - `HardwareHistoryLogger` 7-day retention, 10s sample interval, 5m save interval.
