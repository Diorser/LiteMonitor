using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using LibreHardwareMonitor.Hardware;
using LiteMonitor.src.Core;
using Debug = System.Diagnostics.Debug;

namespace LiteMonitor.src.SystemServices
{
    public class HardwareValueProvider : IDisposable
    {
        private readonly Computer _computer;
        private readonly Settings _cfg;
        private readonly SensorMap _sensorMap;
        private readonly NetworkManager _networkManager;
        private readonly DiskManager _diskManager;
        private readonly FpsCounter _fpsCounter;
        private readonly object _lock;
        private readonly Dictionary<string, float> _lastValidMap; 
        
        // 子服务与处理器
        private readonly PerformanceCounterManager _perfManager;
        private readonly ComponentProcessor _componentProcessor;

        // Tick 级智能缓存 (防止同帧重复计算)
        private readonly Dictionary<string, float> _tickCache = new();

        // 对象级缓存：(Sensor对象)
        private Dictionary<string, ISensor> _manualSensorCache = new();

        private const float AutoMoboTempHardMax = 95f;
        private const float ManualMoboTempHardMax = 125f;

        // 配置版本追踪，用于自动触发预热
        private string _lastPrefCpuFan = "";
        private string _lastPrefCpuPump = "";
        private string _lastPrefCaseFan = "";
        private string _lastPrefMoboTemp = "";
        private string _lastPrefDisk = "";
        private string _lastPrefNet = "";
        private string _lastPrefGpu = "";

        // ★★★ [新增] 温度传感器绑定版本追踪 ★★★
        private string _lastPrefCpuTemp = "";
        private string _lastPrefGpuTemp = "";
        private string _lastPrefVramTemp = "";
        private string _lastPrefMemTemp = "";
        private string _lastPrefSsdTemp = "";
        private string _lastPrefHddTemp = "";
        
        public HardwareValueProvider(Computer c, Settings s, SensorMap map, NetworkManager net, DiskManager disk, FpsCounter fpsCounter,PerformanceCounterManager perfManager, object syncLock, Dictionary<string, float> lastValid)
        {
            _computer = c;
            _cfg = s;
            _sensorMap = map;
            _networkManager = net;
            _diskManager = disk;
            _fpsCounter = fpsCounter;
            _perfManager = perfManager;
            _lock = syncLock;
            _lastValidMap = lastValid;

            // 初始化子服务
            _componentProcessor = new ComponentProcessor(c, s, map);
        }

        // ★★★ [新增] 清空缓存并重新预热（当硬件重载或配置变更时调用） ★★★
        public void PreCacheAllSensors(SensorMap map)
        {
            var newCache = map.GetInternalMap();

            // 记录当前预热的配置版本
            _lastPrefCpuFan = _cfg.PreferredCpuFan;
            _lastPrefCpuPump = _cfg.PreferredCpuPump;
            _lastPrefCaseFan = _cfg.PreferredCaseFan;
            _lastPrefMoboTemp = _cfg.PreferredMoboTemp;
            _lastPrefDisk = _cfg.PreferredDisk;
            _lastPrefNet = _cfg.PreferredNetwork;
            _lastPrefGpu = _cfg.PreferredGpu ?? "";
            _lastPrefCpuTemp = _cfg.PreferredCpuTemp;
            _lastPrefGpuTemp = _cfg.PreferredGpuTemp;
            _lastPrefVramTemp = _cfg.PreferredVramTemp;
            _lastPrefMemTemp = _cfg.PreferredMemTemp;
            _lastPrefSsdTemp = _cfg.PreferredSsdTemp;
            _lastPrefHddTemp = _cfg.PreferredHddTemp;

            // 1. 预查找用户指定的首选传感器 (风扇、水泵、主板温度)
            string[] preferredKeys = { "CPU.Fan", "CPU.Pump", "CASE.Fan", "MOBO.Temp" };
            foreach (var key in preferredKeys)
            {
                string pref = (key == "CPU.Fan") ? _lastPrefCpuFan :
                             (key == "CPU.Pump") ? _lastPrefCpuPump :
                             (key == "CASE.Fan") ? _lastPrefCaseFan : _lastPrefMoboTemp;

                SensorType type = (key == "MOBO.Temp") ? SensorType.Temperature : SensorType.Fan;

                if (!string.IsNullOrEmpty(pref) && !pref.Contains("自动") && !pref.Contains("Auto"))
                {
                    var s = FindSensorReverse(pref, type);
                    if (s != null) newCache[key] = s;
                }
            }

            // 1.5 ★★★ [新增] 应用温度传感器绑定 (CPU/GPU/显存/内存/SSD/HDD) ★★★
            ApplyTempBinding(newCache, "CPU.Temp", _lastPrefCpuTemp);
            ApplyTempBinding(newCache, "GPU.Temp", _lastPrefGpuTemp);
            ApplyTempBinding(newCache, "GPU.VRAM.Temp", _lastPrefVramTemp);
            ApplyTempBinding(newCache, "MEM.Temp", _lastPrefMemTemp);
            ApplyTempBinding(newCache, "SSD.Temp", _lastPrefSsdTemp);
            ApplyTempBinding(newCache, "HDD.Temp", _lastPrefHddTemp);

            // 2. 预查找首选磁盘 (DISK.*)
            if (!string.IsNullOrEmpty(_lastPrefDisk))
            {
                var disk = _computer.Hardware.FirstOrDefault(h => h.HardwareType == HardwareType.Storage && h.Name.Equals(_lastPrefDisk, StringComparison.OrdinalIgnoreCase));
                if (disk != null)
                {
                    foreach (var s in disk.Sensors)
                    {
                        if (s.SensorType == SensorType.Throughput)
                        {
                            if (SensorMap.Has(s.Name, "read")) newCache["DISK.Read"] = s;
                            else if (SensorMap.Has(s.Name, "write")) newCache["DISK.Write"] = s;
                        }
                    }
                    
                    // 独立处理温度筛选逻辑 (复用 DiskManager 算法)
                    var bestTemp = DiskManager.FindBestTempSensor(disk);
                    if (bestTemp != null) newCache["DISK.Temp"] = bestTemp;
                }
            }

            // 3. 预查找首选网络 (NET.*)
            if (!string.IsNullOrEmpty(_lastPrefNet))
            {
                var net = _computer.Hardware.FirstOrDefault(h => h.HardwareType == HardwareType.Network && h.Name.Equals(_lastPrefNet, StringComparison.OrdinalIgnoreCase));
                if (net != null)
                {
                    foreach (var s in net.Sensors)
                    {
                        if (s.SensorType == SensorType.Throughput)
                        {
                            if (SensorMap.Has(s.Name, "upload") || SensorMap.Has(s.Name, "sent") || SensorMap.Has(s.Name, "up")) newCache["NET.Up"] = s;
                            else if (SensorMap.Has(s.Name, "download") || SensorMap.Has(s.Name, "received") || SensorMap.Has(s.Name, "down")) newCache["NET.Down"] = s;
                        }
                    }
                }
            }

            // 4. 原子更新缓存
            lock (_lock)
            {
                _manualSensorCache = newCache;
                _tickCache.Clear();
                _componentProcessor.ClearCache();
            }
        }

        /// <summary>
        /// 极速反向查找：解析保存的字符串（格式：SensorName [HardwareName]）并定位到 ISensor 对象
        /// </summary>
        private ISensor? FindSensorReverse(string savedString, SensorType type)        {
            if (string.IsNullOrEmpty(savedString) || savedString.Contains("Auto") || savedString.Contains("自动")) 
                return null;

            int idx = savedString.LastIndexOf('[');
            if (idx < 0) return null; 

            string targetSensorName = savedString.Substring(0, idx).Trim();
            string targetHardwareName = savedString.Substring(idx + 1).TrimEnd(']');

            ISensor? SearchBranch(IHardware h)
            {
                foreach (var s in h.Sensors)
                {
                    if (s.SensorType == type && s.Name == targetSensorName)
                        return s; 
                }
                foreach (var sub in h.SubHardware)
                {
                    var s = SearchBranch(sub);
                    if (s != null) return s;
                }
                return null;
            }

            // 硬件可能位于子硬件中（如内存条 DIMM），因此按名称递归查找
            IHardware? FindByName(IHardware h)
            {
                if (string.Equals(h.Name, targetHardwareName, StringComparison.OrdinalIgnoreCase))
                    return h;
                foreach (var sub in h.SubHardware)
                {
                    var found = FindByName(sub);
                    if (found != null) return found;
                }
                return null;
            }

            foreach (var hw in _computer.Hardware)
            {
                var target = FindByName(hw);
                if (target != null)
                {
                    return SearchBranch(target);
                }
            }
            return null;
        }

        /// <summary>
        /// ★★★ [新增] 应用温度传感器绑定：将用户指定的传感器写入缓存，覆盖自动识别结果 ★★★
        /// </summary>
        private void ApplyTempBinding(Dictionary<string, ISensor> cache, string targetKey, string pref)
        {
            if (string.IsNullOrWhiteSpace(pref) ||
                pref.Contains("自动", StringComparison.OrdinalIgnoreCase) ||
                pref.Contains("Auto", StringComparison.OrdinalIgnoreCase))
                return;

            var s = FindSensorReverse(pref, SensorType.Temperature);
            if (s != null) cache[targetKey] = s;
        }

        /// <summary>
        /// ★★★ [新增] 判断某分类是否手动绑定了温度传感器 ★★★
        /// </summary>
        private bool IsManualTempBound(string pref)
        {
            return !string.IsNullOrWhiteSpace(pref) &&
                   !pref.Contains("自动", StringComparison.OrdinalIgnoreCase) &&
                   !pref.Contains("Auto", StringComparison.OrdinalIgnoreCase);
        }

        // ★★★ [新增] 分类温度显示模式常量 ★★★
        private const int TempModeSingle = 0;
        private const int TempModeMax = 1;
        private const int TempModeAvg = 2;

        /// <summary>
        /// ★★★ [新增] 内存/SSD/HDD 分类温度取值 ★★★
        /// 模式 0: 单传感器 (走通用兜底, 读取绑定的传感器)
        /// 模式 1: 最高温度 (该分类所有温度传感器中的最大值, 实时)
        /// 模式 2: 平均温度 (该分类所有温度传感器的算术平均值)
        /// </summary>
        private float? GetCategoryTempValue(string key)
        {
            int mode = key == "MEM.Temp" ? _cfg.MemTempDisplayMode :
                       key == "SSD.Temp" ? _cfg.SsdTempDisplayMode :
                       _cfg.HddTempDisplayMode;

            if (mode == TempModeSingle) return null; // 单传感器模式: 交给通用兜底读取绑定传感器

            var values = CollectCategoryTempValues(key);
            if (values.Count == 0) return null;

            return mode == TempModeMax ? Max(values) : Avg(values);
        }

        /// <summary>
        /// 收集指定分类的所有温度传感器实时值
        /// </summary>
        private List<float> CollectCategoryTempValues(string key)
        {
            var values = new List<float>();

            if (key == "MEM.Temp")
            {
                // 内存条温度可能位于 Memory 的子硬件中，整枝扫描
                void ScanMemory(IHardware hw)
                {
                    foreach (var s in hw.Sensors)
                    {
                        if (s.SensorType == SensorType.Temperature &&
                            s.Value is float v && !float.IsNaN(v) && !float.IsInfinity(v) && v > 0f)
                        {
                            values.Add(v);
                        }
                    }
                    foreach (var sub in hw.SubHardware) ScanMemory(sub);
                }
                foreach (var hw in _computer.Hardware)
                {
                    if (hw.HardwareType == HardwareType.Memory &&
                        !SensorMap.Has(hw.Name, "virtual"))
                    {
                        ScanMemory(hw);
                    }
                }
            }
            else
            {
                // SSD / HDD: 按磁盘型号分类筛选
                bool wantHdd = key == "HDD.Temp";
                foreach (var hw in _computer.Hardware)
                {
                    if (hw.HardwareType != HardwareType.Storage) continue;
                    if (DiskManager.IsHddName(hw.Name) != wantHdd) continue;

                    var sensor = DiskManager.FindBestTempSensor(hw);
                    if (sensor?.Value is float v && !float.IsNaN(v) && !float.IsInfinity(v) && v > 0f)
                    {
                        values.Add(v);
                    }
                }
            }

            return values;
        }

        private static float Max(List<float> values)
        {
            float max = float.MinValue;
            foreach (var v in values) if (v > max) max = v;
            return max;
        }

        private static float Avg(List<float> values)
        {
            double sum = 0;
            foreach (var v in values) sum += v;
            return (float)(sum / values.Count);
        }

        public void ClearCache()
        {
            lock (_lock)
            {
                _manualSensorCache.Clear();
                _tickCache.Clear();
                _componentProcessor.ClearCache();
            }
        }

        /// <summary>
        /// 每一轮更新开始时的准备工作（清空帧缓存、检查配置变更、更新电源状态）
        /// </summary>
        public void OnUpdateTickStarted()
        {
            lock (_lock)
            {
                _tickCache.Clear();

                bool gpuChanged = _lastPrefGpu != (_cfg.PreferredGpu ?? "");
                if (gpuChanged)
                {
                    _sensorMap.Rebuild(_computer, _cfg);
                }

                // 自动检测配置变更：如果用户更改了首选风扇/磁盘/显卡，立即自动预热
                if (gpuChanged ||
                    _lastPrefCpuFan != _cfg.PreferredCpuFan ||
                    _lastPrefCpuPump != _cfg.PreferredCpuPump ||
                    _lastPrefCaseFan != _cfg.PreferredCaseFan ||
                    _lastPrefMoboTemp != _cfg.PreferredMoboTemp ||
                    _lastPrefDisk != _cfg.PreferredDisk ||
                    _lastPrefNet != _cfg.PreferredNetwork ||
                    _lastPrefCpuTemp != _cfg.PreferredCpuTemp ||
                    _lastPrefGpuTemp != _cfg.PreferredGpuTemp ||
                    _lastPrefVramTemp != _cfg.PreferredVramTemp ||
                    _lastPrefMemTemp != _cfg.PreferredMemTemp ||
                    _lastPrefSsdTemp != _cfg.PreferredSsdTemp ||
                    _lastPrefHddTemp != _cfg.PreferredHddTemp)
                {
                    PreCacheAllSensors(_sensorMap);
                }
            }
        }


        // ===========================================================
        // ===================== 公共取值入口 =========================
        // ===========================================================
        public float? GetStartupValue(string key)
        {
            if (_lastValidMap.TryGetValue(key, out float lastVal)) return lastVal;

            bool useCounter = _cfg.UseWinPerCounters && _perfManager.IsInitialized;
            if (!useCounter) return null;

            if (key == "CPU.Load")
            {
                var cpuLoad = _perfManager.GetCpuLoad();
                return cpuLoad.HasValue ? Math.Clamp(cpuLoad.Value, 0f, 100f) : null;
            }

            if (key == "CPU.Clock")
            {
                return _perfManager.GetCpuFreq();
            }

            if (key == "MEM.Load")
            {
                var memData = _perfManager.GetMemoryData();
                if (memData.Load.HasValue && Settings.DetectedRamTotalGB <= 0 && _perfManager.TotalMemoryGB > 0.1f)
                {
                    Settings.DetectedRamTotalGB = _perfManager.TotalMemoryGB;
                }
                return memData.Load;
            }

            if (key == "DISK.Read") return _perfManager.GetDiskRead();
            if (key == "DISK.Write") return _perfManager.GetDiskWrite();
            if (key == "DISK.Activity")
            {
                var diskActive = _perfManager.GetDiskActive();
                return diskActive.HasValue ? Math.Clamp(diskActive.Value, 0f, 100f) : null;
            }

            return null;
        }

        public float? GetValue(string key)
        {
            // ★★★ [优化] 使用 TryEnter 避免 UI 线程因后台重载而卡死 ★★★
            // 如果 10ms 内拿不到锁（说明正在重载硬件），直接返回 null
            bool lockTaken = false;
            try
            {
                Monitor.TryEnter(_lock, 10, ref lockTaken);
                if (!lockTaken) 
                {
                    // ★★★ [Fix] 如果无法获取锁（硬件正在重载），优先返回上一帧的有效值，防止 UI 闪烁 ★★★
                    // 因为 _lastValidMap 仅在 GetValue 内部（即 UI 线程）写入，
                    // 而后台线程（UpdateAll/Reload）只读不写或完全不访问它，
                    // 所以此时读取是安全的（虽然没有锁，但没有并发写入）。
                    if (_lastValidMap.TryGetValue(key, out float lastVal)) return lastVal;
                    return null;
                }

                // ★★★ [新增 3] 优先查缓存，如果本帧算过，直接返回 ★★★
                if (_tickCache.TryGetValue(key, out float cachedVal)) return cachedVal;



                // 定义临时结果变量
                float? result = null;
                bool skipGenericFallback = false;
                
                // ★★★ [核心逻辑] 全局开关判断：只有当开关开启，且管理器已初始化成功时，才尝试走计数器 ★★★
                // 这里的 UseWindowsPerformanceCounters 对应 Step 1 中 Settings 新增的属性
                bool useCounter = _cfg.UseWinPerCounters && _perfManager.IsInitialized;

                // ★★★ [终极优化] 使用 switch 替代 if-else 链，实现 O(1) 哈希跳转 ★★★
                switch (key)
                {
                    // 1. CPU.Load
                    case "CPU.Load":
                        if (useCounter)
                        {
                            result = _perfManager.GetCpuLoad();
                            if (result.HasValue && result.Value > 100f) result = 100f;
                        }

                        if (result == null)
                        {
                            // [Fix] 优先使用 LHM 的 "Total" 聚合传感器（与任务管理器一致）
                            // 然后才回退到各核心平均值计算
                            if (_manualSensorCache.TryGetValue("CPU.Load", out var totalSensor) && totalSensor.Value.HasValue)
                            {
                                result = totalSensor.Value.Value;
                            }

                            // 如果 Total 传感器不可用，才回退到核心平均值
                            if (result == null)
                            {
                                result = _componentProcessor.GetCpuLoad();
                            }

                            if (result == null) result = 0f;
                        }
                        break;

                    // 2. CPU.Temp
                    case "CPU.Temp":
                        // ★★★ [新增] 用户绑定了 CPU 温度传感器时，优先读取绑定的传感器 ★★★
                        if (IsManualTempBound(_cfg.PreferredCpuTemp) &&
                            _manualSensorCache.TryGetValue("CPU.Temp", out var boundCpuT) &&
                            boundCpuT.Value is float boundCpuVal && !float.IsNaN(boundCpuVal) && boundCpuVal > 0f)
                        {
                            _lastValidMap["CPU.Temp"] = boundCpuVal;
                            result = boundCpuVal;
                            break;
                        }

                        result = _componentProcessor.GetCpuTemp();
                        if (result == null && _manualSensorCache.TryGetValue("CPU.Temp", out var fallbackT))
                        {
                            result = fallbackT.Value;
                        }
                        if (result == null) result = 0f;
                        break;

                    // 4. 每日流量
                    case "DATA.DayUp":
                        result = TrafficLogger.GetTodayStats().up;
                        break;
                    case "DATA.DayDown":
                        result = TrafficLogger.GetTodayStats().down;
                        break;

                    // 6. 内存
                    case "MEM.Load":
                        if (useCounter)
                        {
                            var memData = _perfManager.GetMemoryData();
                            if (memData.Load.HasValue)
                            {
                                result = memData.Load.Value;
                                if (Settings.DetectedRamTotalGB <= 0 && _perfManager.TotalMemoryGB > 0.1f)
                                {
                                    Settings.DetectedRamTotalGB = _perfManager.TotalMemoryGB;
                                }
                            }
                        }

                        if (result == null)
                        {
                            // 1. 尝试获取基础数据 (Used, Available)
                            // 这是最可靠的数据源，既能算出负载，也能初始化总容量
                            float? usedVal = null;
                            float? availVal = null;
                            if (_manualSensorCache.TryGetValue("MEM.Used", out var u) && u.Value.HasValue) usedVal = u.Value.Value;
                            if (_manualSensorCache.TryGetValue("MEM.Available", out var a) && a.Value.HasValue) availVal = a.Value.Value;

                            // 2. 优先通过计算获取结果 (Used / (Used + Available))
                            // 这种方式能同时确保 Load 百分比和 Total 容量都被正确处理，避免"有负载没容量"的问题
                            if (usedVal.HasValue && availVal.HasValue)
                            {
                                float memTotal = usedVal.Value + availVal.Value;
                                if (memTotal > 0)
                                {
                                    // 初始化总容量 (供容量显示模式使用)
                                    if (Settings.DetectedRamTotalGB <= 0)
                                    {
                                        Settings.DetectedRamTotalGB = memTotal > 512.0f ? memTotal / 1024.0f : memTotal;
                                    }

                                    // 计算负载百分比
                                    result = (usedVal.Value / memTotal) * 100.0f;
                                }
                            }

                            // 3. 兜底：如果无法计算 (缺 Used/Available)，才尝试读取原生 Load 传感器
                            if (result == null && _manualSensorCache.TryGetValue("MEM.Load", out var sLoad) && sLoad.Value.HasValue)
                            {
                                result = sLoad.Value.Value;
                            }
                        }
                        else
                        {
                            break; 
                        }
                        break;

                    // 7. 显存
                    case "GPU.VRAM":
                        float? used = GetValue("GPU.VRAM.Used");
                        float? total = GetValue("GPU.VRAM.Total");
                        if (used.HasValue && total.HasValue && total > 0)
                        {
                            if (Settings.DetectedGpuVramTotalGB <= 0) Settings.DetectedGpuVramTotalGB = total.Value / 1024f;
                            if (total > 10485760) { used /= 1048576f; total /= 1048576f; }
                            result = used / total * 100f;
                        }
                        else
                        {
                            if (_manualSensorCache.TryGetValue("GPU.VRAM.Load", out var s) && s.Value.HasValue) result = s.Value;
                        }
                        break;

                    // 8. 风扇/泵 (带 Max 记录)
                    case "CPU.Fan":
                    case "CPU.Pump":
                    case "CASE.Fan":
                    case "GPU.Fan":
                        if (_manualSensorCache.TryGetValue(key, out var sFan))
                        {
                            result = sFan.Value;
                        }
                        else 
                        {
                            if (_manualSensorCache.TryGetValue(key, out var autoS) && autoS.Value.HasValue)
                                result = autoS.Value.Value;
                        }
                        if (result.HasValue && result.Value < 10000f) 
                            _cfg.UpdateMaxRecord(key, result.Value);
                        break;

                    // 主板温度
                    case "MOBO.Temp":
                        skipGenericFallback = true;
                        if (_manualSensorCache.TryGetValue(key, out var sMobo))
                        {
                            result = ReadMoboTemperature(sMobo);
                        }
                        break;

                    // ★★★ [新增] 内存/SSD/HDD 分类温度 (单传感器/最高/平均) ★★★
                    case "MEM.Temp":
                    case "SSD.Temp":
                    case "HDD.Temp":
                        result = GetCategoryTempValue(key);
                        break;

                    case "FPS":
                        result = _fpsCounter.GetFps();
                        break;

                    // 电池
                    case "BAT.Percent":
                    case "BAT.Power":
                    case "BAT.Voltage":
                    case "BAT.Current":
                    // 电源适配器输入
                    case "BAT.InputPower":
                    case "BAT.InputVoltage":
                    case "BAT.InputCurrent":
                        result = BatteryService.GetBatteryValue(key, _manualSensorCache);
                        break;

                    // 默认分支：处理模糊匹配 (StartsWith/Contains)
                    default:
                        if (key.StartsWith("NET"))
                        {
                            if (_manualSensorCache.TryGetValue(key, out var sNet))
                            {
                                result = sNet.Value;
                            }
                            
                            if (result == null)
                            {
                                result = _networkManager.GetBestValue(key, _computer, _cfg, _lastValidMap, _lock);
                            }
                        }
                        else if (key.StartsWith("DISK"))
                        {
                            // ★★★ [新增] 多磁盘温度：DISK.Temp@<磁盘名> 直接读取指定磁盘 ★★★
                            if (key.StartsWith(DiskManager.TempKeyPrefix, StringComparison.OrdinalIgnoreCase))
                            {
                                result = _diskManager.GetTempByDiskName(
                                    DiskManager.GetDiskNameFromTempKey(key),
                                    _computer, key, _lastValidMap, _lock);
                                break;
                            }

                            bool isSpecificDisk = !string.IsNullOrEmpty(_cfg.PreferredDisk);
                            if (useCounter && !isSpecificDisk)
                            {
                                if (key == "DISK.Read") result = _perfManager.GetDiskRead();
                                else if (key == "DISK.Write") result = _perfManager.GetDiskWrite();
                                else if (key == "DISK.Activity") 
                                {
                                    result = _perfManager.GetDiskActive();
                                    if (result.HasValue) result = Math.Clamp(result.Value, 0f, 100f);
                                }
                            }

                            if (result == null && _manualSensorCache.TryGetValue(key, out var sDisk))
                            {
                                result = sDisk.Value;
                            }

                            if (result == null)
                            {
                                result = _diskManager.GetBestValue(key, _computer, _cfg, _lastValidMap, _lock);
                            }
                        }
                        else if (key.StartsWith(Settings.MemoryTempKeyPrefix, StringComparison.OrdinalIgnoreCase))
                        {
                            // ★★★ [新增] 多内存温度：按智能名定位内存条温度传感器，读取交给通用兜底 ★★★
                            if (!_manualSensorCache.ContainsKey(key))
                            {
                                var memSensor = FindSensorReverse(
                                    Settings.GetMemoryNameFromTempKey(key), SensorType.Temperature);
                                if (memSensor != null) _manualSensorCache[key] = memSensor;
                            }
                        }
                        else if (key.Contains("Clock") || key.Contains("Power"))
                        {
                            if (useCounter && key == "CPU.Clock")
                            {
                                result = _perfManager.GetCpuFreq();
                            }
                            
                            if (result == null)
                            {
                                result = _componentProcessor.GetCompositeValue(key, _manualSensorCache);
                            }
                        }
                        break;
                }

                // 10. 通用传感器查找 (兜底)
                // ★★★ [优化] 移除锁和 _sensorMap 查找，直接查静态缓存 ★★★
                if (!skipGenericFallback && result == null && _manualSensorCache.TryGetValue(key, out var sGen))
                {
                    var val = sGen.Value;
                    if (val.HasValue && !float.IsNaN(val.Value)) 
                    { 
                        _lastValidMap[key] = val.Value; 
                        result = val.Value; 
                    }
                    else if (_lastValidMap.TryGetValue(key, out var last))
                    {
                        result = last;
                    }
                }

                // ★★★ [新增 4] 写入缓存并返回 ★★★
                if (result.HasValue)
                {
                    _tickCache[key] = result.Value;
                    return result.Value;
                }

                return null;
            }
            finally
            {
                if (lockTaken) Monitor.Exit(_lock);
            }
        }

        private float? ReadMoboTemperature(ISensor sensor)
        {
            bool manualSensor = IsManualMoboTemperatureSelected();
            var raw = sensor.Value;
            if (!raw.HasValue || float.IsNaN(raw.Value) || float.IsInfinity(raw.Value) || raw.Value <= 0f)
            {
                return GetLastValidMoboTemperature(manualSensor);
            }

            float value = raw.Value;
            bool overHardMax = manualSensor ? value > ManualMoboTempHardMax : value >= AutoMoboTempHardMax;
            if (overHardMax)
            {
                return GetLastValidMoboTemperature(manualSensor);
            }

            _lastValidMap["MOBO.Temp"] = value;
            return value;
        }

        private bool IsManualMoboTemperatureSelected()
        {
            string pref = _cfg.PreferredMoboTemp ?? "";
            return !string.IsNullOrWhiteSpace(pref) &&
                   !pref.Contains("自动", StringComparison.OrdinalIgnoreCase) &&
                   !pref.Contains("Auto", StringComparison.OrdinalIgnoreCase);
        }

        private float? GetLastValidMoboTemperature(bool manualSensor)
        {
            float max = manualSensor ? ManualMoboTempHardMax : AutoMoboTempHardMax;
            return _lastValidMap.TryGetValue("MOBO.Temp", out float last) &&
                   last > 0f &&
                   last <= max
                ? last
                : null;
        }

        public void Dispose()
        {
        }
    }
}
