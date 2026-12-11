using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Management;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using LiteMonitor.src.Core;

namespace LiteMonitor.src.SystemServices
{
    /// <summary>
    /// 任务管理器「性能」页所需的补充信息（现有硬件采集层没有覆盖的部分）。
    /// <para>静态信息（CPU 拓扑/缓存、内存插槽、磁盘容量、网卡、显卡驱动）低频采集并缓存；</para>
    /// <para>动态信息（进程/线程/句柄数、内存细分、磁盘平均响应时间）按秒级缓存。</para>
    /// <para>所有取值失败都返回 null，由调用方决定是否隐藏该字段。</para>
    /// </summary>
    public sealed class TaskManagerInfoService : IDisposable
    {
        // =========================================================
        // 数据模型
        // =========================================================
        public sealed class CpuStaticInfo
        {
            public string Name { get; set; } = "";
            public int? BaseSpeedMHz { get; set; }
            public int? Sockets { get; set; }
            public int? Cores { get; set; }
            public int? LogicalProcessors { get; set; }
            public bool? Virtualization { get; set; }
            public int? L1CacheKB { get; set; }
            public int? L2CacheKB { get; set; }
            public int? L3CacheKB { get; set; }
        }

        public sealed class MemoryStaticInfo
        {
            public int? SpeedMHz { get; set; }
            public int? SlotsUsed { get; set; }
            public int? SlotsTotal { get; set; }
            public string FormFactor { get; set; } = "";
            public double? HardwareReservedGB { get; set; }
        }

        public sealed class DiskStaticInfo
        {
            public string Name { get; set; } = "";
            public bool IsSystemDisk { get; set; }
            public double? CapacityGB { get; set; }
            public double? FormattedGB { get; set; }
            public double? PageFileGB { get; set; }
            public bool HasPageFileOnSystem { get; set; }
            public string MediaType { get; set; } = "";
        }

        public sealed class NetworkStaticInfo
        {
            public string Name { get; set; } = "";
            public string ConnectionType { get; set; } = "";
            public string Ssid { get; set; } = "";
            public int? SignalQuality { get; set; }
            public string IPv4 { get; set; } = "";
            public string IPv6 { get; set; } = "";
            public long? LinkSpeedBps { get; set; }
        }

        public sealed class GpuStaticInfo
        {
            public string Name { get; set; } = "";
            public string DriverVersion { get; set; } = "";
            public double? VramTotalGB { get; set; }
        }

        public sealed class ProcessCounts
        {
            public int? Processes { get; set; }
            public int? Threads { get; set; }
            public int? Handles { get; set; }
        }

        public sealed class MemoryDynamicInfo
        {
            public double? TotalGB { get; set; }
            public double? InUseGB { get; set; }
            public double? AvailableGB { get; set; }
            public double? CommittedGB { get; set; }
            public double? CommitLimitGB { get; set; }
            public double? CachedGB { get; set; }
            public double? PagedPoolMB { get; set; }
            public double? NonPagedPoolMB { get; set; }
            // 内存组合（使用中 / 已修改 / 待机 / 可用）
            public double? ModifiedGB { get; set; }
            public double? StandbyGB { get; set; }
            public double? FreeGB { get; set; }
        }

        /// <summary>单张显卡的 WMI 静态信息。</summary>
        public sealed class GpuMetaInfo
        {
            public string DriverVersion { get; set; } = "";
            public string DriverDate { get; set; } = "";
            public string Location { get; set; } = "";
        }

        /// <summary>物理磁盘拓扑（用于「磁盘 N (X:)」的自动识别）。</summary>
        public sealed class DiskTopologyItem
        {
            public int Index { get; set; }
            public string Model { get; set; } = "";
            public ulong SizeBytes { get; set; }
            public string MediaType { get; set; } = "";
            public List<string> Letters { get; set; } = new();
        }

        /// <summary>单个网卡信息。</summary>
        public sealed class NicInfo
        {
            public string Name { get; set; } = "";
            public string Description { get; set; } = "";
            public string ConnectionType { get; set; } = "";
            public long Speed { get; set; }
            public string IPv4 { get; set; } = "";
            public string IPv6 { get; set; } = "";
            public string Ssid { get; set; } = "";
            public int? SignalQuality { get; set; }
        }

        // =========================================================
        // 单例与后台刷新
        // =========================================================
        private static readonly TaskManagerInfoService _instance = new TaskManagerInfoService();
        public static TaskManagerInfoService Instance => _instance;

        private readonly object _staticLock = new object();
        private CpuStaticInfo _cpu = new CpuStaticInfo();
        private MemoryStaticInfo _memory = new MemoryStaticInfo();
        private DiskStaticInfo _disk = new DiskStaticInfo();
        private NetworkStaticInfo _network = new NetworkStaticInfo();
        private GpuStaticInfo _gpu = new GpuStaticInfo();
        private List<DiskTopologyItem> _diskTopology = new();
        private Dictionary<string, string> _gpuDrivers = new(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, GpuMetaInfo> _gpuMeta = new(StringComparer.OrdinalIgnoreCase);
        private List<NicInfo> _nics = new();

        private volatile ProcessCounts _processes = new ProcessCounts();
        private DateTime _lastStaticRefresh = DateTime.MinValue;
        private DateTime _lastNetworkRefresh = DateTime.MinValue;
        private int _started = 0;
        private volatile bool _disposed = false;

        // 动态计数器
        private PerformanceCounter? _cacheBytesCounter;
        private PerformanceCounter? _pagedPoolCounter;
        private PerformanceCounter? _nonPagedPoolCounter;
        private PerformanceCounter? _diskResponseCounter;
        private PerformanceCounter? _modifiedCounter;
        private PerformanceCounter? _freeCounter;
        private PerformanceCounter? _standbyCounter;
        private DateTime _lastCounterRead = DateTime.MinValue;
        private readonly object _counterLock = new object();
        private double? _cachedGB;
        private double? _pagedPoolMB;
        private double? _nonPagedPoolMB;
        private double? _diskResponseMs;
        private double? _modifiedGB;
        private double? _freeGB;
        private double? _standbyGB;

        private TaskManagerInfoService() { }

        /// <summary>首次访问时启动后台采集（静态 10 分钟一次，进程计数 3 秒一次）。</summary>
        public void EnsureStarted()
        {
            if (Interlocked.Exchange(ref _started, 1) == 1) return;
            Task.Run(RefreshLoop);
        }

        private async Task RefreshLoop()
        {
            while (!_disposed)
            {
                try
                {
                    if ((DateTime.Now - _lastStaticRefresh).TotalMinutes >= 10)
                    {
                        RefreshStatic();
                    }
                    else if ((DateTime.Now - _lastNetworkRefresh).TotalSeconds >= 30)
                    {
                        RefreshNetwork();
                    }

                    RefreshProcessCounts();
                }
                catch { }

                await Task.Delay(3000).ConfigureAwait(false);
            }
        }

        public CpuStaticInfo Cpu { get { lock (_staticLock) return _cpu; } }
        public MemoryStaticInfo Memory { get { lock (_staticLock) return _memory; } }
        public DiskStaticInfo Disk { get { lock (_staticLock) return _disk; } }
        public NetworkStaticInfo Network { get { lock (_staticLock) return _network; } }
        public GpuStaticInfo Gpu { get { lock (_staticLock) return _gpu; } }
        public List<DiskTopologyItem> DiskTopology { get { lock (_staticLock) return _diskTopology; } }
        public Dictionary<string, string> GpuDrivers { get { lock (_staticLock) return _gpuDrivers; } }
        public Dictionary<string, GpuMetaInfo> GpuMeta { get { lock (_staticLock) return _gpuMeta; } }
        public List<NicInfo> Nics { get { lock (_staticLock) return _nics; } }
        public ProcessCounts Processes => _processes;

        // =========================================================
        // 静态信息
        // =========================================================
        private void RefreshStatic()
        {
            var cpu = ReadCpuStatic();
            var mem = ReadMemoryStatic();
            var disk = ReadDiskStatic();
            var gpu = ReadGpuStatic();
            var topology = ReadDiskTopology();
            var meta = ReadGpuMeta();

            lock (_staticLock)
            {
                _cpu = cpu;
                _memory = mem;
                _disk = disk;
                _gpu = gpu;
                _diskTopology = topology;
                _gpuMeta = meta;
                _gpuDrivers = meta.ToDictionary(kv => kv.Key, kv => kv.Value.DriverVersion, StringComparer.OrdinalIgnoreCase);
            }

            RefreshNetwork();
            _lastStaticRefresh = DateTime.Now;
        }

        /// <summary>物理磁盘拓扑：索引、型号、容量、介质类型、挂载的盘符。</summary>
        private static List<DiskTopologyItem> ReadDiskTopology()
        {
            var list = new List<DiskTopologyItem>();

            try
            {
                using var searcher = new ManagementObjectSearcher("SELECT Index, Model, Size, MediaType FROM Win32_DiskDrive");
                foreach (ManagementObject obj in searcher.Get())
                {
                    using (obj)
                    {
                        var item = new DiskTopologyItem
                        {
                            Index = ReadInt(obj, "Index") ?? list.Count,
                            Model = (obj["Model"] as string ?? "").Trim(),
                            MediaType = (obj["MediaType"] as string ?? "").Trim()
                        };
                        if (obj["Size"] is ulong size) item.SizeBytes = size;
                        list.Add(item);
                    }
                }
            }
            catch { }

            try
            {
                using var searcher = new ManagementObjectSearcher("SELECT Antecedent, Dependent FROM Win32_LogicalDiskToPartition");
                foreach (ManagementObject obj in searcher.Get())
                {
                    using (obj)
                    {
                        string antecedent = obj["Antecedent"]?.ToString() ?? "";
                        string dependent = obj["Dependent"]?.ToString() ?? "";

                        var diskMatch = System.Text.RegularExpressions.Regex.Match(antecedent, @"PHYSICALDRIVE(\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                        var letterMatch = System.Text.RegularExpressions.Regex.Match(dependent, @"DeviceID=""([A-Za-z]:)""");
                        if (!diskMatch.Success || !letterMatch.Success) continue;

                        int index = int.Parse(diskMatch.Groups[1].Value);
                        var item = list.FirstOrDefault(x => x.Index == index);
                        if (item == null) continue;

                        string letter = letterMatch.Groups[1].Value.ToUpperInvariant();
                        if (!item.Letters.Contains(letter)) item.Letters.Add(letter);
                    }
                }
            }
            catch { }

            list.Sort((a, b) => a.Index.CompareTo(b.Index));
            return list;
        }

        /// <summary>所有显卡的驱动版本 / 日期 / 物理位置（按型号名匹配）。</summary>
        private static Dictionary<string, GpuMetaInfo> ReadGpuMeta()
        {
            var map = new Dictionary<string, GpuMetaInfo>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using var searcher = new ManagementObjectSearcher("SELECT Name, DriverVersion, DriverDate FROM Win32_VideoController");
                foreach (ManagementObject obj in searcher.Get())
                {
                    using (obj)
                    {
                        string name = (obj["Name"] as string ?? "").Trim();
                        if (string.IsNullOrEmpty(name)) continue;

                        map[name] = new GpuMetaInfo
                        {
                            DriverVersion = (obj["DriverVersion"] as string ?? "").Trim(),
                            DriverDate = FormatWmiDate(obj["DriverDate"] as string)
                        };
                    }
                }
            }
            catch { }

            // 物理位置（PCI 总线 x、设备 y、功能 z）
            try
            {
                using var searcher = new ManagementObjectSearcher(
                    "SELECT Name, LocationInformation FROM Win32_PnPEntity WHERE PNPClass='Display'");
                foreach (ManagementObject obj in searcher.Get())
                {
                    using (obj)
                    {
                        string name = (obj["Name"] as string ?? "").Trim();
                        string location = (obj["LocationInformation"] as string ?? "").Trim();
                        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(location)) continue;

                        if (map.TryGetValue(name, out var meta)) meta.Location = location;
                    }
                }
            }
            catch { }

            return map;
        }

        private static string FormatWmiDate(string? raw)
        {
            if (string.IsNullOrEmpty(raw) || raw.Length < 8) return "";
            if (DateTime.TryParseExact(raw.Substring(0, 8), "yyyyMMdd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            {
                return date.Year + "/" + date.Month + "/" + date.Day;
            }
            return "";
        }

        private static CpuStaticInfo ReadCpuStatic()
        {
            var info = new CpuStaticInfo();

            // 型号与基准频率：注册表（比 WMI 快且不依赖 WMI 服务）
            try
            {
                using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
                if (key != null)
                {
                    if (key.GetValue("ProcessorNameString") is string name) info.Name = name.Trim();
                    if (key.GetValue("~MHz") is int mhz && mhz > 0) info.BaseSpeedMHz = mhz;
                }
            }
            catch { }

            try
            {
                int logical = Environment.ProcessorCount;
                if (logical > 0) info.LogicalProcessors = logical;
            }
            catch { }

            try
            {
                int sockets = 0, cores = 0, logicalSum = 0;
                bool? virt = null;

                using (var searcher = new ManagementObjectSearcher("SELECT NumberOfCores, NumberOfLogicalProcessors, SocketCount, VirtualizationFirmwareEnabled FROM Win32_Processor"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        using (obj)
                        {
                            sockets += ReadInt(obj, "SocketCount") ?? 1;
                            cores += ReadInt(obj, "NumberOfCores") ?? 0;
                            logicalSum += ReadInt(obj, "NumberOfLogicalProcessors") ?? 0;

                            if (virt == null)
                            {
                                object? raw = obj["VirtualizationFirmwareEnabled"];
                                if (raw != null) virt = Convert.ToBoolean(raw, CultureInfo.InvariantCulture);
                            }
                        }
                    }
                }

                if (sockets > 0) info.Sockets = sockets;
                if (cores > 0) info.Cores = cores;
                if (logicalSum > 0) info.LogicalProcessors = logicalSum;
                info.Virtualization = virt;
            }
            catch { }

            try
            {
                int l1 = 0, l2 = 0, l3 = 0;
                using (var searcher = new ManagementObjectSearcher("SELECT Level, MaxCacheSize FROM Win32_CacheMemory"))
                {
                    foreach (ManagementObject obj in searcher.Get())
                    {
                        using (obj)
                        {
                            int level = ReadInt(obj, "Level") ?? 0;
                            int size = ReadInt(obj, "MaxCacheSize") ?? 0;
                            if (size <= 0) continue;
                            if (level == 3) l1 += size;
                            else if (level == 4) l2 += size;
                            else if (level == 5) l3 += size;
                        }
                    }
                }

                if (l1 > 0) info.L1CacheKB = l1;
                if (l2 > 0) info.L2CacheKB = l2;
                if (l3 > 0) info.L3CacheKB = l3;
            }
            catch { }

            return info;
        }

        private static MemoryStaticInfo ReadMemoryStatic()
        {
            var info = new MemoryStaticInfo();
            ulong installedBytes = 0;
            int moduleCount = 0;
            int? speed = null;
            uint? formFactor = null;

            try
            {
                using var searcher = new ManagementObjectSearcher("SELECT Capacity, Speed, FormFactor FROM Win32_PhysicalMemory");
                foreach (ManagementObject obj in searcher.Get())
                {
                    using (obj)
                    {
                        moduleCount++;
                        if (obj["Capacity"] is ulong cap) installedBytes += cap;

                        int? s = ReadInt(obj, "Speed");
                        if (s.HasValue && s.Value > 0 && (!speed.HasValue || s.Value > speed.Value)) speed = s;

                        if (formFactor == null)
                        {
                            int? f = ReadInt(obj, "FormFactor");
                            if (f.HasValue && f.Value > 0) formFactor = (uint)f.Value;
                        }
                    }
                }
            }
            catch { }

            if (speed.HasValue) info.SpeedMHz = speed;
            if (moduleCount > 0) info.SlotsUsed = moduleCount;
            if (formFactor.HasValue) info.FormFactor = MapFormFactor(formFactor.Value);

            try
            {
                int devices = 0;
                using var searcher = new ManagementObjectSearcher("SELECT MemoryDevices FROM Win32_PhysicalMemoryArray");
                foreach (ManagementObject obj in searcher.Get())
                {
                    using (obj) devices += ReadInt(obj, "MemoryDevices") ?? 0;
                }
                if (devices > 0) info.SlotsTotal = devices;
            }
            catch { }

            // 为硬件保留 = 物理内存总量 - 已安装内存条容量之和
            try
            {
                if (installedBytes > 0 && TryGetMemoryStatus(out var status))
                {
                    double total = status.ullTotalPhys / 1073741824.0;
                    double installed = installedBytes / 1073741824.0;
                    double reserved = total - installed;
                    if (reserved >= 0) info.HardwareReservedGB = reserved;
                }
            }
            catch { }

            return info;
        }

        private static DiskStaticInfo ReadDiskStatic()
        {
            var info = new DiskStaticInfo();
            var cfg = Settings.Load();

            string root = "";
            try { root = Path.GetPathRoot(Environment.SystemDirectory) ?? ""; } catch { }
            info.IsSystemDisk = !string.IsNullOrEmpty(root);

            try
            {
                if (!string.IsNullOrEmpty(root))
                {
                    var drive = new DriveInfo(root);
                    if (drive.IsReady)
                    {
                        info.CapacityGB = drive.TotalSize / 1073741824.0;
                        info.FormattedGB = (drive.TotalSize - drive.TotalFreeSpace) / 1073741824.0;
                    }
                }
            }
            catch { }

            // 磁盘型号：沿用现有采集层的选择结果
            string diskName = !string.IsNullOrEmpty(cfg.PreferredDisk) ? cfg.PreferredDisk : (cfg.LastAutoDisk ?? "");
            info.Name = diskName;
            if (!string.IsNullOrEmpty(diskName))
            {
                info.MediaType = DiskManager.IsHddName(diskName) ? "HDD" : "SSD";
            }

            try
            {
                double pageFileMB = 0;
                string systemDrive = "";
                try { systemDrive = (System.IO.Path.GetPathRoot(Environment.SystemDirectory) ?? "").TrimEnd('\\'); } catch { }

                using var searcher = new ManagementObjectSearcher("SELECT Name, AllocatedBaseSize FROM Win32_PageFileUsage");
                foreach (ManagementObject obj in searcher.Get())
                {
                    using (obj)
                    {
                        pageFileMB += ReadInt(obj, "AllocatedBaseSize") ?? 0;

                        string path = (obj["Name"] as string ?? "").Trim();
                        if (systemDrive.Length > 0 && path.StartsWith(systemDrive, StringComparison.OrdinalIgnoreCase))
                            info.HasPageFileOnSystem = true;
                    }
                }
                if (pageFileMB > 0) info.PageFileGB = pageFileMB / 1024.0;
            }
            catch { }

            return info;
        }

        private static GpuStaticInfo ReadGpuStatic()
        {
            var info = new GpuStaticInfo();
            var cfg = Settings.Load();

            string preferred = cfg.PreferredGpu ?? "";
            string lhmName = "";
            try
            {
                var options = HardwareScanner.ListAllGpuOptions(HardwareMonitor.Instance?.ComputerInstance!);
                if (options.Count > 0)
                {
                    var match = options.FirstOrDefault(o => string.Equals(o.Value, preferred, StringComparison.OrdinalIgnoreCase))
                                ?? options[0];
                    lhmName = match.Name;
                }
            }
            catch { }

            try
            {
                using var searcher = new ManagementObjectSearcher("SELECT Name, DriverVersion, AdapterRAM FROM Win32_VideoController");
                ManagementObject? fallback = null;
                ManagementObject? matched = null;

                foreach (ManagementObject obj in searcher.Get())
                {
                    string? name = obj["Name"] as string;
                    if (string.IsNullOrEmpty(name)) { obj.Dispose(); continue; }

                    if (matched == null && !string.IsNullOrEmpty(lhmName) &&
                        name!.IndexOf(lhmName, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        matched = obj;
                        continue;
                    }

                    if (fallback == null) { fallback = obj; continue; }
                    obj.Dispose();
                }

                var target = matched ?? fallback;
                if (target != null)
                {
                    using (target)
                    {
                        info.Name = (target["Name"] as string) ?? lhmName;
                        info.DriverVersion = (target["DriverVersion"] as string) ?? "";
                        if (target["AdapterRAM"] is uint ram && ram > 0) info.VramTotalGB = ram / 1073741824.0;
                    }
                }
            }
            catch { }

            if (string.IsNullOrEmpty(info.Name)) info.Name = lhmName;
            if (Settings.DetectedGpuVramTotalGB > 0) info.VramTotalGB = Settings.DetectedGpuVramTotalGB;

            return info;
        }

        private void RefreshNetwork()
        {
            var list = new List<NicInfo>();
            var primary = new NetworkStaticInfo();
            var cfg = Settings.Load();

            try
            {
                var nics = NetworkInterface.GetAllNetworkInterfaces()
                    .Where(n => n.OperationalStatus == OperationalStatus.Up &&
                                n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                    .ToList();

                // Wi-Fi 信息只解析一次，赋给无线网卡
                ReadWifiStatus(out string ssid, out int? signal);

                foreach (var nic in nics)
                {
                    var item = new NicInfo
                    {
                        Name = nic.Name,
                        Description = nic.Description,
                        ConnectionType = nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? "Wi-Fi" : "Ethernet"
                    };

                    try { if (nic.Speed > 0) item.Speed = nic.Speed; } catch { }

                    foreach (var addr in nic.GetIPProperties().UnicastAddresses)
                    {
                        if (addr.Address.AddressFamily == AddressFamily.InterNetwork && string.IsNullOrEmpty(item.IPv4))
                            item.IPv4 = addr.Address.ToString();
                        else if (addr.Address.AddressFamily == AddressFamily.InterNetworkV6 && string.IsNullOrEmpty(item.IPv6))
                            item.IPv6 = addr.Address.ToString();
                    }

                    if (item.ConnectionType == "Wi-Fi" && !string.IsNullOrEmpty(ssid))
                    {
                        item.Ssid = ssid;
                        item.SignalQuality = signal;
                    }

                    list.Add(item);
                }

                // 主网卡（兼容单网卡信息）
                if (list.Count > 0)
                {
                    string preferred = !string.IsNullOrEmpty(cfg.PreferredNetwork) ? cfg.PreferredNetwork : (cfg.LastAutoNetwork ?? "");
                    var target = list.FirstOrDefault(n =>
                                    n.Name.Equals(preferred, StringComparison.OrdinalIgnoreCase) ||
                                    n.Description.Equals(preferred, StringComparison.OrdinalIgnoreCase))
                                ?? list.FirstOrDefault(n => !IsVirtualAdapter(n.Name) && !IsVirtualAdapter(n.Description))
                                ?? list[0];

                    primary.Name = target.Name;
                    primary.ConnectionType = target.ConnectionType;
                    primary.Ssid = target.Ssid;
                    primary.SignalQuality = target.SignalQuality;
                    primary.IPv4 = target.IPv4;
                    primary.IPv6 = target.IPv6;
                    primary.LinkSpeedBps = target.Speed > 0 ? target.Speed : null;
                }
            }
            catch { }

            lock (_staticLock)
            {
                _nics = list;
                _network = primary;
            }
            _lastNetworkRefresh = DateTime.Now;
        }

        private static void ReadWifiStatus(out string ssid, out int? signal)
        {
            ssid = "";
            signal = null;

            try
            {
                var psi = new ProcessStartInfo("netsh", "wlan show interfaces")
                {
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };

                using var process = Process.Start(psi);
                if (process == null) return;

                string output = process.StandardOutput.ReadToEnd();
                if (!process.WaitForExit(3000)) { try { process.Kill(); } catch { } return; }

                foreach (string rawLine in output.Split('\n'))
                {
                    string line = rawLine.Trim();
                    int colon = line.IndexOf(':');
                    if (colon <= 0) continue;

                    string key = line.Substring(0, colon).Trim();
                    string value = line.Substring(colon + 1).Trim();

                    if (key.Equals("SSID", StringComparison.OrdinalIgnoreCase))
                    {
                        ssid = value;
                    }
                    else if (key.Equals("Signal", StringComparison.OrdinalIgnoreCase))
                    {
                        string digits = new string(value.Where(char.IsDigit).ToArray());
                        if (int.TryParse(digits, out int quality)) signal = quality;
                    }
                }
            }
            catch { }
        }

        private static bool IsVirtualAdapter(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string[] keywords = { "virtual", "vmware", "hyper-v", "hyper v", "vbox", "loopback", "tunnel", "tap", "tun", "bluetooth", "zerotier", "tailscale", "wan miniport" };
            return keywords.Any(k => name.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static string MapFormFactor(uint code) => code switch
        {
            6 => "DIMM",
            10 => "SODIMM",
            9 => "RIMM",
            5 => "SIMM",
            _ => ""
        };

        // =========================================================
        // 动态信息
        // =========================================================
        private void RefreshProcessCounts()
        {
            try
            {
                var processes = Process.GetProcesses();
                int count = processes.Length;
                long threads = 0;
                long handles = 0;

                foreach (var p in processes)
                {
                    try
                    {
                        threads += p.Threads.Count;
                        handles += p.HandleCount;
                    }
                    catch { }
                    finally { p.Dispose(); }
                }

                _processes = new ProcessCounts { Processes = count, Threads = (int)Math.Min(threads, int.MaxValue), Handles = (int)Math.Min(handles, int.MaxValue) };
            }
            catch { }
        }

        /// <summary>内存细分（总量/使用中/可用/已提交/已缓存/分页缓冲池）。</summary>
        public MemoryDynamicInfo GetMemoryDynamic()
        {
            var info = new MemoryDynamicInfo();

            if (TryGetMemoryStatus(out var status))
            {
                double total = status.ullTotalPhys / 1073741824.0;
                double avail = status.ullAvailPhys / 1073741824.0;
                info.TotalGB = total;
                info.AvailableGB = avail;
                info.InUseGB = Math.Max(0, total - avail);
                info.CommitLimitGB = status.ullTotalPageFile / 1073741824.0;
                info.CommittedGB = (status.ullTotalPageFile - status.ullAvailPageFile) / 1073741824.0;
            }

            ReadCounters();
            info.CachedGB = _cachedGB;
            info.PagedPoolMB = _pagedPoolMB;
            info.NonPagedPoolMB = _nonPagedPoolMB;
            info.ModifiedGB = _modifiedGB;
            info.FreeGB = _freeGB;
            info.StandbyGB = _standbyGB;
            return info;
        }

        /// <summary>磁盘平均响应时间（毫秒）。</summary>
        public double? GetDiskResponseMs()
        {
            ReadCounters();
            return _diskResponseMs;
        }

        // ---- 按物理磁盘索引的平均响应时间 ----
        private readonly Dictionary<int, PerformanceCounter?> _diskRespCounters = new();
        private readonly Dictionary<int, double?> _diskRespValues = new();
        private List<string> _diskInstanceNames = new();
        private DateTime _lastDiskRespRead = DateTime.MinValue;

        /// <summary>指定物理磁盘（Win32_DiskDrive.Index）的平均响应时间（毫秒）。</summary>
        public double? GetDiskResponseMs(int diskIndex)
        {
            lock (_counterLock)
            {
                if ((DateTime.Now - _lastDiskRespRead).TotalMilliseconds >= 1000)
                {
                    _lastDiskRespRead = DateTime.Now;
                    RefreshDiskResponse();
                }
                return _diskRespValues.TryGetValue(diskIndex, out var value) ? value : null;
            }
        }

        /// <summary>指定物理磁盘的活动时间百分比（% Disk Time）。</summary>
        public double? GetDiskActivePercent(int diskIndex)
        {
            lock (_counterLock)
            {
                if ((DateTime.Now - _lastDiskRespRead).TotalMilliseconds >= 1000)
                {
                    _lastDiskRespRead = DateTime.Now;
                    RefreshDiskResponse();
                }
                return _diskActiveValues.TryGetValue(diskIndex, out var value) ? value : null;
            }
        }

        private readonly Dictionary<int, PerformanceCounter?> _diskActiveCounters = new();
        private readonly Dictionary<int, double?> _diskActiveValues = new();

        private void RefreshDiskResponse()
        {
            try
            {
                if (_diskInstanceNames.Count == 0 && PerformanceCounterCategory.Exists("PhysicalDisk"))
                {
                    _diskInstanceNames = new PerformanceCounterCategory("PhysicalDisk").GetInstanceNames().ToList();
                }
            }
            catch { }

            foreach (string instance in _diskInstanceNames)
            {
                var match = System.Text.RegularExpressions.Regex.Match(instance, @"^(\d+)\b");
                if (!match.Success) continue;

                int index = int.Parse(match.Groups[1].Value);

                if (!_diskRespCounters.TryGetValue(index, out var counter) || counter == null)
                {
                    counter = CreateCounter("PhysicalDisk", "Avg. Disk sec/Transfer", instance);
                    _diskRespCounters[index] = counter;
                }

                double? seconds = SafeRead(counter);
                _diskRespValues[index] = seconds.HasValue ? seconds.Value * 1000.0 : null;

                if (!_diskActiveCounters.TryGetValue(index, out var activeCounter) || activeCounter == null)
                {
                    // 活动时间 = 100 - 空闲时间（与任务管理器一致；% Disk Time 会重复计数、超过 100%）
                    activeCounter = CreateCounter("PhysicalDisk", "% Idle Time", instance);
                    _diskActiveCounters[index] = activeCounter;
                }

                double? idle = SafeRead(activeCounter);
                if (idle.HasValue)
                {
                    double active = 100.0 - idle.Value;
                    _diskActiveValues[index] = Math.Max(0, Math.Min(100.0, active));
                }
                else
                {
                    _diskActiveValues[index] = null;
                }
            }
        }

        private void ReadCounters()
        {
            lock (_counterLock)
            {
                if ((DateTime.Now - _lastCounterRead).TotalMilliseconds < 1000) return;
                _lastCounterRead = DateTime.Now;

                if (_cacheBytesCounter == null) _cacheBytesCounter = CreateCounter("Memory", "Cache Bytes");
                if (_pagedPoolCounter == null) _pagedPoolCounter = CreateCounter("Memory", "Pool Paged Bytes");
                if (_nonPagedPoolCounter == null) _nonPagedPoolCounter = CreateCounter("Memory", "Pool Nonpaged Bytes");
                if (_diskResponseCounter == null) _diskResponseCounter = CreateCounter("PhysicalDisk", "Avg. Disk sec/Transfer", "_Total");

                if (_modifiedCounter == null) _modifiedCounter = CreateCounter("Memory", "Modified Page List Bytes");
                if (_freeCounter == null) _freeCounter = CreateCounter("Memory", "Free & Zero Page List Bytes");
                if (_standbyCounter == null) _standbyCounter = CreateCounter("Memory", "Standby Cache Normal Priority Bytes");

                double? modified = SafeRead(_modifiedCounter);
                _modifiedGB = modified.HasValue ? modified.Value / 1073741824.0 : null;

                double? free = SafeRead(_freeCounter);
                _freeGB = free.HasValue ? free.Value / 1073741824.0 : null;

                double? standby = SafeRead(_standbyCounter);
                _standbyGB = standby.HasValue ? standby.Value / 1073741824.0 : null;

                double? cache = SafeRead(_cacheBytesCounter);
                _cachedGB = cache.HasValue ? cache.Value / 1073741824.0 : null;

                double? paged = SafeRead(_pagedPoolCounter);
                _pagedPoolMB = paged.HasValue ? paged.Value / 1048576.0 : null;

                double? nonPaged = SafeRead(_nonPagedPoolCounter);
                _nonPagedPoolMB = nonPaged.HasValue ? nonPaged.Value / 1048576.0 : null;

                double? resp = SafeRead(_diskResponseCounter);
                _diskResponseMs = resp.HasValue ? resp.Value * 1000.0 : null;
            }
        }

        private static PerformanceCounter? CreateCounter(string category, string counter, string instance = "")
        {
            try
            {
                if (!PerformanceCounterCategory.Exists(category)) return null;
                return string.IsNullOrEmpty(instance)
                    ? new PerformanceCounter(category, counter)
                    : new PerformanceCounter(category, counter, instance);
            }
            catch { return null; }
        }

        private static double? SafeRead(PerformanceCounter? counter)
        {
            if (counter == null) return null;
            try
            {
                double value = counter.NextValue();
                return double.IsNaN(value) || double.IsInfinity(value) ? null : value;
            }
            catch { return null; }
        }

        private static int? ReadInt(ManagementBaseObject obj, string property)
        {
            try
            {
                object? raw = obj[property];
                if (raw == null) return null;
                return Convert.ToInt32(raw, CultureInfo.InvariantCulture);
            }
            catch { return null; }
        }

        // =========================================================
        // Win32 内存状态
        // =========================================================
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private class MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;

            public MEMORYSTATUSEX()
            {
                dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
            }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX lpBuffer);

        private static bool TryGetMemoryStatus(out MEMORYSTATUSEX status)
        {
            status = new MEMORYSTATUSEX();
            try { return GlobalMemoryStatusEx(status); }
            catch { return false; }
        }

        public void Dispose()
        {
            _disposed = true;
            try { _cacheBytesCounter?.Dispose(); } catch { }
            try { _pagedPoolCounter?.Dispose(); } catch { }
            try { _nonPagedPoolCounter?.Dispose(); } catch { }
            try { _diskResponseCounter?.Dispose(); } catch { }
            try { _modifiedCounter?.Dispose(); } catch { }
            try { _freeCounter?.Dispose(); } catch { }
            try { _standbyCounter?.Dispose(); } catch { }
        }
    }
}
