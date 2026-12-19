using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LibreHardwareMonitor.Hardware;
using LiteMonitor.src.Core;

namespace LiteMonitor.src.SystemServices
{
    public class DiskManager
    {
        // ★★★ [新增] 2. 记录每个硬盘最后一次活跃的时间 (用于判断是否深睡)
        private Dictionary<IHardware, DateTime> _diskLastActiveTime = new Dictionary<IHardware, DateTime>();
        // 磁盘智能缓存
        private IHardware? _cachedDiskHw;
        private DateTime _lastDiskScan = DateTime.MinValue;
        // ★★★ [新增] 静态缓存：避免 DriveInfo 与盘符字符串重复创建 ★★★
        private static readonly Dictionary<char, DriveInfo> _driveInfoCache = new();
        private static readonly string _sysPrefix = InitSysPrefix();

        private static string InitSysPrefix()
        {
            try { return Path.GetPathRoot(Environment.SystemDirectory)?.Substring(0, 2) ?? ""; }
            catch { return ""; }
        }

        public void ClearCache()
        {
            _diskLastActiveTime.Clear();
            _cachedDiskHw = null;
            // 可以选择清理 DriveInfo 缓存，也可以保留（因为它通常不变）
            _driveInfoCache.Clear();
        }

        // ===========================================================
        // 更新逻辑 (原 UpdateAll 中的部分)
        // ===========================================================
        public void ProcessUpdate(IHardware hw, Settings cfg, bool isSlowScanTick, bool needDiskBgScan)
        {
            // 1. 严格遵守首选磁盘锁定
            if (!string.IsNullOrEmpty(cfg.PreferredDisk) && 
                !hw.Name.Equals(cfg.PreferredDisk, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            // 初始化活跃时间记录
            if (!_diskLastActiveTime.ContainsKey(hw)) _diskLastActiveTime[hw] = DateTime.Now;

            // 判断是否是当前 UI 上显示的那个盘
            bool isTarget = (_cachedDiskHw != null && hw == _cachedDiskHw) ||
                            (hw.Name == cfg.LastAutoDisk) ||
                            (hw.Name == cfg.PreferredDisk);
            
            bool shouldUpdate = false;
            double idleMinutes = (DateTime.Now - _diskLastActiveTime[hw]).TotalMinutes;

            // === 🧠 智能退避核心逻辑 ===
            if (isTarget)
            {
                shouldUpdate = true;
            }
            else
            {
                // B. 如果是后台盘（比如你的 E 盘）：
                if (idleMinutes > 5) shouldUpdate = false; // [💤 深睡模式]
                else if (idleMinutes > 1) { if (needDiskBgScan) shouldUpdate = true; } // [❄️ 冷却模式]
                else { if (isSlowScanTick) shouldUpdate = true; } // [🔥 活跃模式]
            }

            // 执行更新
            if (shouldUpdate)
            {
                hw.Update();
                // ★★★ 检查是否有流量，如果有，重置活跃计时器 ★★★
                bool hasTraffic = false;
                foreach (var s in hw.Sensors)
                {
                    if (s.SensorType == SensorType.Throughput && s.Value.HasValue && s.Value.Value > 1024) // > 1KB/s
                    {
                        hasTraffic = true;
                        break;
                    }
                }
                if (hasTraffic) _diskLastActiveTime[hw] = DateTime.Now;
            }
        }

        // ===========================================================
        // 获取最佳磁盘数值 (已简化：Preferred 逻辑已移至 ValueProvider 静态缓存)
        // ===========================================================
        public float? GetBestValue(string key, Computer computer, Settings cfg, Dictionary<string, float> lastValidMap, object syncLock)
        {
            // 1. 运行时缓存 (针对自动选择模式)
            if (_cachedDiskHw != null)
            {
                // ★★★ 【修复 2】存活检查：防止持有僵尸对象的引用 ★★★
                if (!computer.Hardware.Contains(_cachedDiskHw))
                {
                    _cachedDiskHw = null;
                }
                else
                {
                    float? cachedVal = ReadDiskSensor(_cachedDiskHw, key, lastValidMap, syncLock);
                    // 有读写活动或冷却期内，直接返回
                    // ★★★ [新增] 温度支持 ★★★
                    if ((cachedVal.HasValue && cachedVal.Value > 0.1f) || key.Contains("Temp", StringComparison.Ordinal) || (DateTime.Now - _lastDiskScan).TotalSeconds < 10)
                        return cachedVal;
                }
            }
            // === [核心修复] 逻辑分区处理：使用缓存的 DriveInfo (无 Split 字符串分配) ===
            // key 格式如: DISK.C.Used
            if (key.Length >= 8 &&
                key.StartsWith("DISK.", StringComparison.OrdinalIgnoreCase) &&
                char.IsLetter(key[5]) &&
                key[6] == '.')
            {
                char driveChar = char.ToUpperInvariant(key[5]);
                int nextDot = key.IndexOf('.', 7);
                ReadOnlySpan<char> typeSpan = nextDot >= 0 ? key.AsSpan(7, nextDot - 7) : key.AsSpan(7);

                if (!_driveInfoCache.TryGetValue(driveChar, out var di))
                {
                    try
                    {
                        di = new DriveInfo(driveChar + ":\\");
                        _driveInfoCache[driveChar] = di;
                    }
                    catch { return null; }
                }

                if (typeSpan.Equals("Used", StringComparison.Ordinal))
                {
                    try
                    {
                        // IsReady 不会产生 Volume 字符串垃圾
                        if (di.IsReady) return (100f - (float)((double)di.TotalFreeSpace / di.TotalSize * 100.0));
                    }
                    catch { return 0f; }
                }
            }
            // ★★★ [新增] B. 尝试启动时缓存 (Settings 记忆) ★★★
            if (_cachedDiskHw == null && !string.IsNullOrEmpty(cfg.LastAutoDisk))
            {
                IHardware? savedHw = null;
                foreach (var h in computer.Hardware)
                {
                    if (h.Name == cfg.LastAutoDisk) { savedHw = h; break; }
                }
                if (savedHw != null)
                {
                    _cachedDiskHw = savedHw;
                    _lastDiskScan = DateTime.Now;
                    return ReadDiskSensor(savedHw, key, lastValidMap, syncLock);
                }
            }

            // C. 全盘扫描
            string sysPrefix = _sysPrefix;

            IHardware? bestHw = null;
            double bestScore = double.MinValue;
            ISensor? bestTarget = null;

            foreach (var hw in computer.Hardware)
            {
                if (hw.HardwareType != HardwareType.Storage) continue;

                bool isSystem = false;
                if (!string.IsNullOrEmpty(sysPrefix))
                {
                    if (SensorMap.Has(hw.Name, sysPrefix))
                    {
                        isSystem = true;
                    }
                    else
                    {
                        foreach (var s in hw.Sensors)
                        {
                            if (SensorMap.Has(s.Name, sysPrefix)) { isSystem = true; break; }
                        }
                    }
                }
                ISensor? read = null, write = null;
                foreach (var s in hw.Sensors)
                {
                    if (s.SensorType != SensorType.Throughput) continue;
                    if (read == null && SensorMap.Has(s.Name, "read")) read = s;
                    if (write == null && SensorMap.Has(s.Name, "write")) write = s;
                }
                if (read == null && write == null) continue;

                double score = (read?.Value ?? 0) + (write?.Value ?? 0);
                if (isSystem) score += 1e9; // 系统盘优先

                if (score > bestScore)
                {
                    bestScore = score;
                    bestHw = hw;
                    bestTarget = (key == "DISK.Read") ? read : write;
                }
            }

            // D. 更新缓存
            if (bestHw != null)
            {
                _cachedDiskHw = bestHw;
                _lastDiskScan = DateTime.Now;
                
                // ★★★ [新增] 记住这次的选择 ★★★
                if (cfg.LastAutoDisk != bestHw.Name)
                {
                    cfg.LastAutoDisk = bestHw.Name;
                }
            }

            if (bestTarget?.Value is float v && !float.IsNaN(v))
            {
                lock (syncLock) lastValidMap[key] = v;
                return v;
            }
            
            // ★★★ [新增] 温度支持补漏 ★★★
            if (key == "DISK.Temp" && bestHw != null) return ReadDiskSensor(bestHw, key, lastValidMap, syncLock);

            lock (syncLock) { if (lastValidMap.TryGetValue(key, out var last)) return last; }
            return null;
        }

        public static ISensor? FindBestTempSensor(IHardware hw)
        {
            ISensor? best = null;
            foreach (var s in hw.Sensors)
            {
                if (s.SensorType == SensorType.Temperature)
                {
                    // 排除干扰项
                    if (s.Name.IndexOf("warning", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        s.Name.IndexOf("critical", StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;

                    if (s.Name == "Temperature") return s;
                    if (best == null) best = s;
                }
            }
            return best;
        }

        private float? ReadDiskSensor(IHardware hw, string key, Dictionary<string, float> lastValidMap, object syncLock)
        {
            // ★★★ [新增] 温度支持 ★★★
            if (key == "DISK.Temp")
            {
                var best = FindBestTempSensor(hw);
                if (best != null) return SafeRead(best, key, lastValidMap, syncLock);
                return null;
            }

            foreach (var s in hw.Sensors)
            {
                if (s.SensorType != SensorType.Throughput) continue;
                if (key == "DISK.Read" && SensorMap.Has(s.Name, "read")) return SafeRead(s, key, lastValidMap, syncLock);
                if (key == "DISK.Write" && SensorMap.Has(s.Name, "write")) return SafeRead(s, key, lastValidMap, syncLock);
            }
            return SafeRead(null, key, lastValidMap, syncLock);
        }

        private float? SafeRead(ISensor? s, string key, Dictionary<string, float> lastValidMap, object syncLock)
        {
            if (s?.Value is float v && !float.IsNaN(v))
            {
                lock (syncLock) lastValidMap[key] = v;
                return v;
            }
            lock (syncLock) { if (lastValidMap.TryGetValue(key, out var last)) return last; }
            return null;
        }
    }
}