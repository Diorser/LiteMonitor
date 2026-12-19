using System;
using System.Linq;
using LiteMonitor.src.SystemServices.InfoService;

namespace LiteMonitor.src.Core
{
    public enum MetricType
    {
        Percent,    // Load, BatPercent
        Temperature,// Temp
        Memory,     // Mem, Vram
        DataSize,   // Data Total
        DataSpeed,  // Net, Disk
        Frequency,  // Clock
        Power,      // Power
        Voltage,    // Voltage
        Current,    // Current
        RPM,        // Fan, Pump
        FPS,        // FPS
        Unknown
    }

    /// <summary>
    /// LiteMonitor 核心指标处理工具
    /// 包含：类型解析、数据格式化、阈值评估、状态管理
    /// </summary>
    public static class MetricUtils
    {
        // =========================================================
        // 1. 全局状态 (自动缓存，3秒刷新)
        // =========================================================
        private static long _lastPowerCheck = 0;// 上次刷新电源功耗时间
        private static bool _lastAc = false;// 是否接通电源
        private static bool _lastCharging = false;// 是否正在充电 (排除充满/保护)

        /// <summary>
        /// 获取当前电源状态 (Unified)
        /// AcOnline: 是否接通电源
        /// IsCharging: 是否正在充电 (排除充满/保护)
        /// </summary>
        public static (bool AcOnline, bool IsCharging) GetPowerStatus()
        {
            long now = Environment.TickCount64;
            if (now - _lastPowerCheck > 3000) // 3000ms 自动节流
            {
                _lastPowerCheck = now;
                try
                {
                    var s = System.Windows.Forms.SystemInformation.PowerStatus;
                    _lastAc = s.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online;
                    _lastCharging = (s.BatteryChargeStatus & System.Windows.Forms.BatteryChargeStatus.Charging) == System.Windows.Forms.BatteryChargeStatus.Charging;
                }
                catch { }
            }
            return (_lastAc, _lastCharging);
        }
        
        // [Optimization] Cache data size units
        private static readonly string[] _dataSizes = { "KB", "MB", "GB", "TB", "PB" };

        public const int STATE_SAFE = 0;
        public const int STATE_WARN = 1;
        public const int STATE_CRIT = 2;

        // =========================================================
        // 2. 类型解析 (原 MetricHelper)
        // =========================================================
        public static MetricType GetType(string key)
        {
            if (string.IsNullOrEmpty(key)) return MetricType.Unknown;
            
            if (key.Equals("FPS", StringComparison.OrdinalIgnoreCase)) return MetricType.FPS;
            if (key.StartsWith("BAT", StringComparison.OrdinalIgnoreCase))
            {
                if (key.IndexOf("Percent", StringComparison.OrdinalIgnoreCase) >= 0) return MetricType.Percent;
                if (key.IndexOf("Voltage", StringComparison.OrdinalIgnoreCase) >= 0) return MetricType.Voltage;
                if (key.IndexOf("Current", StringComparison.OrdinalIgnoreCase) >= 0) return MetricType.Current;
                if (key.IndexOf("Power", StringComparison.OrdinalIgnoreCase) >= 0) return MetricType.Power;
                return MetricType.Percent;
            }
            if (key.IndexOf("MEM", StringComparison.OrdinalIgnoreCase) >= 0 || 
                key.IndexOf("VRAM", StringComparison.OrdinalIgnoreCase) >= 0) return MetricType.Memory;

            if (key.IndexOf("LOAD", StringComparison.OrdinalIgnoreCase) >= 0) return MetricType.Percent;
            if (key.IndexOf("TEMP", StringComparison.OrdinalIgnoreCase) >= 0) return MetricType.Temperature;
            if (key.IndexOf("CLOCK", StringComparison.OrdinalIgnoreCase) >= 0) return MetricType.Frequency;
            if (key.IndexOf("POWER", StringComparison.OrdinalIgnoreCase) >= 0) return MetricType.Power;
            if (key.IndexOf("VOLTAGE", StringComparison.OrdinalIgnoreCase) >= 0) return MetricType.Voltage;
            if (key.IndexOf("FAN", StringComparison.OrdinalIgnoreCase) >= 0 || 
                key.IndexOf("PUMP", StringComparison.OrdinalIgnoreCase) >= 0) return MetricType.RPM;
            if (key.StartsWith("NET", StringComparison.OrdinalIgnoreCase) || 
                key.StartsWith("DISK", StringComparison.OrdinalIgnoreCase)) return MetricType.DataSpeed;
            if (key.IndexOf("DATA", StringComparison.OrdinalIgnoreCase) >= 0) return MetricType.DataSize;
            
            return MetricType.Unknown;
        }

        // =========================================================
        // 3. 格式化逻辑 (原 Formatter)
        // =========================================================

        /// <summary>
        /// 获取纯数值字符串 (已处理缩放、舍入、紧凑模式)
        /// </summary>
        public static string GetValueStr(string key, float? value, bool compact = false, string? userFormat = null)
        {
            return GetValueStrInternal(key, GetType(key), value, compact, userFormat, null);
        }

        internal static string GetValueStrInternal(string key, MetricType type, float? value, bool compact, string? userFormat, Settings? cfg)
        {
            float v = value ?? 0.0f;

            // 1. 内存特殊处理 (容量 vs 百分比)
            if (type == MetricType.Memory)
            {
                cfg ??= Settings.Load();
                if (cfg.MemoryDisplayMode == 1 && !IsPercentUnitOverride(userFormat)) // 容量模式
                {
                    double totalGB = (key.IndexOf("MEM", StringComparison.OrdinalIgnoreCase) >= 0)
                        ? Settings.DetectedRamTotalGB
                        : Settings.DetectedGpuVramTotalGB;

                    if (totalGB > 0)
                    {
                        // 转换为字节 -> 格式化 -> 取数值部分
                        // [Refactor] 使用自适应格式化 (-1)，确保 100GB 时不显示 .0
                        return FormatDataSizeParts((v / 100.0) * totalGB * 1073741824.0, -1).val;
                    }
                }
            }

            // 2. 数据量/速度 (自动单位缩放)
            if (type == MetricType.DataSpeed || type == MetricType.DataSize)
            {
                return FormatDataSizeParts(v, -1).val;
            }

            // 4. 标准模式 (Panel)
            if (type == MetricType.FPS || type == MetricType.RPM) return v.ToString("0");
            if (type == MetricType.Frequency) return (v / 1000f).ToString("F1"); // 频率保持 F1，通常 GHz 需要一位小数

            // 内存百分比、负载、温度、功耗等
            return FormatValueAdaptive(v, -1);
        }

        private static bool IsPercentUnitOverride(string? userFormat)
        {
            if (string.IsNullOrWhiteSpace(userFormat)) return false;
            return !userFormat.Contains("{u}", StringComparison.OrdinalIgnoreCase) &&
                   userFormat.Contains("%", StringComparison.Ordinal);
        }

        /// <summary>
        /// 内部通用的数值格式化逻辑 (自适应小数点)
        /// </summary>
        private static string FormatValueAdaptive(double val, int decimals)
        {
            if (decimals >= 0)
            {
                // [Fix] 即使是固定模式，如果数值 >= 99.95，也遵循用户习惯显示为整数
                // 除非 decimals > 1 (通常是电压/电流等需要高精度的场合)
                if (val >= 99.95 && decimals <= 1) return val.ToString("0");

                // 固定小数位模式：避免为常见精度分配 new string('0', decimals) 与拼接字符串
                string format = decimals switch
                {
                    0 => "0",
                    1 => "0.0",
                    2 => "0.00",
                    3 => "0.000",
                    4 => "0.0000",
                    _ => "0." + new string('0', decimals)
                };
                return val.ToString(format);
            }

            // 自适应模式 (decimals < 0)
            if (val < 9.995) return val.ToString("0.00");   // 0.00 - 9.99
            if (val < 99.95) return val.ToString("0.0");   // 10.0 - 99.9
            return val.ToString("0");                      // 100+
        }

        public enum UnitContext
        {
            Panel,          // 主界面 (完整, 带空格)
            Taskbar,        // 任务栏 (紧凑, 无空格)
            SettingsPanel,  // 设置界面 - 主界面预览 (带占位符)
            SettingsTaskbar // 设置界面 - 任务栏预览 (带占位符)
        }

        /// <summary>
        /// 获取单位字符串 (处理上下文、动态单位)
        /// </summary>
        public static string GetUnitStr(string key, float? value, UnitContext context)
        {
            return GetUnitStrInternal(key, GetType(key), value, context, null);
        }

        internal static string GetUnitStrInternal(string key, MetricType type, float? value, UnitContext context, Settings? cfg)
        {
            // 1. 内存 (GB vs %)
            if (type == MetricType.Memory)
            {
                cfg ??= Settings.Load();
                if (cfg.MemoryDisplayMode != 1) return "%";
                if (context == UnitContext.SettingsPanel || context == UnitContext.SettingsTaskbar) return "{u}";

                double totalGB = (key.IndexOf("MEM", StringComparison.OrdinalIgnoreCase) >= 0) ? Settings.DetectedRamTotalGB : Settings.DetectedGpuVramTotalGB;

                return (totalGB > 0 && value.HasValue)
                    ? FormatDataSizeUnit((value.Value / 100.0) * totalGB * 1073741824.0)
                    : "GB";
            }

            // 2. 数据 (动态单位)
            if (type == MetricType.DataSpeed || type == MetricType.DataSize)
            {
                // Settings 模式下，返回 {u} 占位符，提示用户这是动态单位
                // 仅 SettingsPanel 和 SettingsTaskbar 返回占位符
                if (context == UnitContext.SettingsPanel || context == UnitContext.SettingsTaskbar)
                {
                    if (type == MetricType.DataSpeed)
                        return context == UnitContext.SettingsTaskbar ? "{u}" : "{u}/s";
                    return "{u}";
                }

                // 仅计算单位，避免冗余数值 ToString 分配
                string u = FormatDataSizeUnit(value ?? 0);

                if (type == MetricType.DataSpeed)
                    return context == UnitContext.Taskbar ? u : u + "/s";

                return u;
            }

            // ★★★ [2] 新增：如果是插件项，去 InfoService 查默认单位 ★★★
            if (key.StartsWith("DASH.", StringComparison.OrdinalIgnoreCase))
            {
                // 尝试获取刚才 SyncService 注入的单位
                string u = InfoService.Instance.GetValue(key + ".Unit");
                if (!string.IsNullOrEmpty(u)) return u;
            }

            // 3. 电池充电后缀：先守卫 BAT 前缀，避免非电池项调用 GetPowerStatus()
            string suffix = "";
            if (key.StartsWith("BAT", StringComparison.OrdinalIgnoreCase)
                && context != UnitContext.SettingsPanel
                && context != UnitContext.SettingsTaskbar)
            {
                var pStatus = GetPowerStatus();
                if (pStatus.AcOnline && pStatus.IsCharging)
                    suffix = "⚡";
            }

            // 4. 标准单位表
            return type switch
            {
                MetricType.Percent     => suffix.Length == 0 ? "%" : "%" + suffix,
                MetricType.Temperature => "°C",
                MetricType.Frequency   => "GHz",
                MetricType.Power       => suffix.Length == 0 ? "W" : "W" + suffix,
                MetricType.Voltage     => suffix.Length == 0 ? "V" : "V" + suffix,
                MetricType.Current     => suffix.Length == 0 ? "A" : "A" + suffix,
                // Taskbar 和 SettingsTaskbar 使用简写
                MetricType.FPS         => (context == UnitContext.Taskbar || context == UnitContext.SettingsTaskbar) ? "F" : " FPS",
                MetricType.RPM         => (context == UnitContext.Taskbar || context == UnitContext.SettingsTaskbar) ? "R" : " RPM",
                _ => ""
            };
        }

        public static string GetSampleValueStr(string key)
        {
            var type = GetType(key);
            //if (type == MetricType.Memory && Settings.Load().MemoryDisplayMode == 1) return "99.9";
            
            return type switch
            {
                MetricType.Frequency => "9.9",// GHz
                // MetricType.Voltage => "1.25",// V
                MetricType.RPM => "9999", // RPM
                MetricType.DataSpeed => "9.9.",// MB
                MetricType.DataSize => "9.9.",// MB
                _ => "99.9"
            };
        }

        public static string GetDisplayUnit(string key, string calculatedUnit, string? userFormat)
        {
            if (string.IsNullOrEmpty(userFormat))
            {
                if (userFormat != null) return ""; // Empty = Hide
                return calculatedUnit;
            }
            return userFormat.Contains("{u}", StringComparison.Ordinal)
                ? userFormat.Replace("{u}", calculatedUnit, StringComparison.Ordinal)
                : userFormat;
        }

        private static string FormatDataSizeUnit(double bytes)
        {
            double len = bytes / 1024.0;
            int order = 0;
            while (len >= 1000 && order < _dataSizes.Length - 1)
            {
                order++;
                len /= 1024.0;
            }
            return _dataSizes[order];
        }

        internal static (string val, string unit) FormatMetricParts(string key, MetricType type, float value, UnitContext context, string? userFormat, Settings cfg)
        {
            if (type == MetricType.DataSpeed || type == MetricType.DataSize)
            {
                var (val, u) = FormatDataSizeParts(value, -1);
                string unit = (type == MetricType.DataSpeed && context != UnitContext.Taskbar) ? u + "/s" : u;
                return (val, unit);
            }

            if (type == MetricType.Memory && cfg.MemoryDisplayMode == 1)
            {
                double totalGB = (key.IndexOf("MEM", StringComparison.OrdinalIgnoreCase) >= 0)
                    ? Settings.DetectedRamTotalGB
                    : Settings.DetectedGpuVramTotalGB;

                if (IsPercentUnitOverride(userFormat))
                {
                    string unit = (totalGB > 0)
                        ? FormatDataSizeUnit((value / 100.0) * totalGB * 1073741824.0)
                        : "GB";
                    return (FormatValueAdaptive(value, -1), unit);
                }

                if (totalGB > 0)
                {
                    return FormatDataSizeParts((value / 100.0) * totalGB * 1073741824.0, -1);
                }

                return (FormatValueAdaptive(value, -1), "GB");
            }

            return (
                GetValueStrInternal(key, type, value, context == UnitContext.Taskbar, userFormat, cfg),
                GetUnitStrInternal(key, type, value, context, cfg)
            );
        }
        // [Refactor] 统一数据大小格式化逻辑
        
        /// <summary>
        /// 将字节数转换为带单位的友好显示，返回数值字符串与单位字符串。
        /// </summary>
        public static (string val, string unit) FormatDataSizeParts(double bytes, int decimals = -1)
        {
            // [Optimization] Use cached array
            // string[] sizes = { "KB", "MB", "GB", "TB", "PB" };

            // 将字节转换为 KB 作为基准
            double len = bytes / 1024.0;

            // 逐级放大单位，直到数值小于 1000 或到达最大单位
            // [Optimize] 使用 1000 而不是 1024 作为阈值，避免出现 "1023 KB" 这种较长的字符串，提前转换为 "0.99 MB"
            int order = 0;
            while (len >= 1000 && order < _dataSizes.Length - 1)
            {
                order++;
                len /= 1024.0;
            }

            // 返回格式化后的数值与对应单位
            return (FormatValueAdaptive(len, decimals), _dataSizes[order]);
        }

        public static string FormatDataSize(double bytes, string suffix = "", int decimals = -1)
        {
            var (val, unit) = FormatDataSizeParts(bytes, decimals);
            return $"{val}{unit}{suffix}";
        }



        // =========================================================
        // 4. 评估逻辑 (原 MetricEvaluator)
        // =========================================================
        public static int GetState(string key, double value)
        {
            return GetStateInternal(key, GetType(key), value, null);
        }

        internal static int GetStateInternal(string key, MetricType type, double value, Settings? cfg)
        {
            if (double.IsNaN(value)) return STATE_SAFE;
            if (key.StartsWith("BAT", StringComparison.OrdinalIgnoreCase) && value < 0) return STATE_SAFE;

            double checkValue = value;

            // 对于动态范围的指标 (CPU频率, 功耗, 转速, FPS)，
            // 状态判断应该基于它们相对于"历史最大值"的百分比，而不是绝对数值。
            // 例如：如果 CPU 频率跑到了 历史最大值的 90%，就认为是高负载(红色)。
            // 否则 4.0GHz 可能永远触发不了阈值。
            if (type is MetricType.Frequency or MetricType.Power or MetricType.RPM or MetricType.FPS or MetricType.Voltage or MetricType.Current)
            {
                checkValue = GetAdaptivePercentageInternal(key, value, cfg) * 100.0;

                if (checkValue >= 90) return STATE_CRIT;
                if (checkValue >= 80) return STATE_WARN;
                return STATE_SAFE;
            }
            else if (type is MetricType.DataSpeed or MetricType.DataSize)
            {
                checkValue = value / 1048576.0; // To MB
            }

            var (warn, crit) = GetThresholdsInternal(key, type, cfg);

            // 电池低电量反向判断
            if (key.Equals("BAT.Percent", StringComparison.OrdinalIgnoreCase))
            {
                if (checkValue <= crit) return STATE_CRIT;
                if (checkValue <= warn) return STATE_WARN;
                return STATE_SAFE;
            }

            if (checkValue >= crit) return STATE_CRIT;
            if (checkValue >= warn) return STATE_WARN;

            return STATE_SAFE;
        }

        public static (double warn, double crit) GetThresholds(string key)
        {
            return GetThresholdsInternal(key, GetType(key), null);
        }

        private static (double warn, double crit) GetThresholdsInternal(string key, MetricType type, Settings? cfg)
        {
            cfg ??= Settings.Load();
            var th = cfg.Thresholds;

            return type switch
            {
                MetricType.Temperature => (th.Temp.Warn, th.Temp.Crit),
                MetricType.DataSpeed => key.StartsWith("NET", StringComparison.Ordinal)
                    ? (key.IndexOf("UP", StringComparison.OrdinalIgnoreCase) >= 0 ? (th.NetUpMB.Warn, th.NetUpMB.Crit) : (th.NetDownMB.Warn, th.NetDownMB.Crit))
                    : (th.DiskIOMB.Warn, th.DiskIOMB.Crit),
                MetricType.DataSize => (key.IndexOf("UP", StringComparison.OrdinalIgnoreCase) >= 0 ? (th.DataUpMB.Warn, th.DataUpMB.Crit) : (th.DataDownMB.Warn, th.DataDownMB.Crit)),
                MetricType.Percent => key.Equals("BAT.Percent", StringComparison.OrdinalIgnoreCase) ? (60, 20) : (th.Load.Warn, th.Load.Crit),
                _ => (th.Load.Warn, th.Load.Crit)
            };
        }

        /// <summary>
        /// 计算进度条显示值 (0.0 - 1.0)
        /// 包含自适应最大值逻辑和最小视觉宽度修正 (5%)
        /// </summary>
        public static double GetProgressValue(string key, double value)
        {
            return GetProgressValueInternal(key, GetType(key), value, null);
        }

        internal static double GetProgressValueInternal(string key, MetricType type, double value, Settings? cfg)
        {
            double rawPct;

            if (type is MetricType.Frequency or MetricType.Power or MetricType.RPM or MetricType.FPS or MetricType.Voltage or MetricType.Current)
                rawPct = GetAdaptivePercentageInternal(key, value, cfg);
            else
                rawPct = value / 100.0;

            // 2. 负值处理 (充电状态) - 统一返回 1.0 (满条)，颜色由状态决定
            if (rawPct < 0) rawPct = Math.Abs(rawPct);

            // 3. 视觉修正：限制在 [0.05, 1.0] 之间
            // 确保即使数值很小也能看到一条细线
            return Math.Max(0.05, Math.Min(1.0, rawPct));
        }

        public static double GetAdaptivePercentage(string key, double val)
        {
            return GetAdaptivePercentageInternal(key, val, null);
        }

        private static double GetAdaptivePercentageInternal(string key, double val, Settings? cfg)
        {
            cfg ??= Settings.Load();
            float max = 1.0f;

            if (key == "CPU.Clock") max = cfg.RecordedMaxCpuClock;
            else if (key == "CPU.Power") max = cfg.RecordedMaxCpuPower;
            else if (key == "GPU.Clock") max = cfg.RecordedMaxGpuClock;
            else if (key == "GPU.Power") max = cfg.RecordedMaxGpuPower;
            else if (key == "CPU.Fan") max = cfg.RecordedMaxCpuFan;
            else if (key == "CPU.Pump") max = cfg.RecordedMaxCpuPump;
            else if (key == "CASE.Fan") max = cfg.RecordedMaxChassisFan;
            else if (key == "GPU.Fan") max = cfg.RecordedMaxGpuFan;
            else if (key == "FPS") max = cfg.RecordedMaxFps;
            else if (key == "CPU.Voltage") max = 1.6f;
            else if (key == "BAT.Power") max = 100f;
            else if (key == "BAT.Voltage") max = 20f;
            else if (key == "BAT.Current") max = 5f;

            if (max < 1) max = 1;
            double pct = val / max;
            return pct > 1.0 ? 1.0 : pct;
        }
        
        // =========================================================
        // 5. 基础转换
        // =========================================================
        public static int ParseInt(string s) => int.TryParse(new string(s?.Where(c => char.IsDigit(c) || c == '-').ToArray()), out int v) ? v : 0;
        public static double ParseDouble(string s) => double.TryParse(new string(s?.Where(c => char.IsDigit(c) || c == '.' || c == '-').ToArray()), out double v) ? v : 0;
        public static string ToStr(double v, string format = "F1") => v.ToString(format);
    }
}
