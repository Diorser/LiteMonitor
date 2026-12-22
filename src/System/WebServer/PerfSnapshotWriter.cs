using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using LibreHardwareMonitor.Hardware;
using LiteMonitor.src.Core;
using LiteMonitor.src.SystemServices;
using LiteMonitor.src.SystemServices.InfoService;

namespace LiteMonitor.src.WebServer
{
    /// <summary>
    /// 生成任务管理器「性能」页所需的 JSON 数据段（快照中的 "perf" 对象）。
    /// <para>磁盘 / 网卡 / 显卡均为数组，自动识别数量；字段无数据时写 null，前端据此隐藏。</para>
    /// </summary>
    public static class PerfSnapshotWriter
    {
        public static void Write(Utf8JsonWriter writer)
        {
            var hw = HardwareMonitor.Instance;

            writer.WriteStartObject("perf");
            writer.WriteNumber("ts", DateTimeOffset.Now.ToUnixTimeMilliseconds());

            if (hw == null)
            {
                writer.WriteEndObject();
                return;
            }

            var info = TaskManagerInfoService.Instance;
            info.EnsureStarted();

            WriteCpu(writer, hw, info);
            WriteMemory(writer, hw, info);
            WriteDisks(writer, hw, info);
            WriteNetworks(writer, hw, info);
            WriteGpus(writer, hw, info);

            writer.WriteEndObject();
        }

        // =========================================================
        // CPU
        // =========================================================
        private static void WriteCpu(Utf8JsonWriter writer, HardwareMonitor? hw, TaskManagerInfoService info)
        {
            var s = info.Cpu;
            var p = info.Processes;

            writer.WriteStartObject("cpu");
            writer.WriteString("name", s.Name ?? "");
            WriteNumber(writer, "base", s.BaseSpeedMHz);
            WriteNumber(writer, "sockets", s.Sockets);
            WriteNumber(writer, "cores", s.Cores);
            WriteNumber(writer, "logical", s.LogicalProcessors);
            WriteBool(writer, "virt", s.Virtualization);
            WriteNumber(writer, "l1", s.L1CacheKB);
            WriteNumber(writer, "l2", s.L2CacheKB);
            WriteNumber(writer, "l3", s.L3CacheKB);

            WriteNumber(writer, "load", Get(hw, "CPU.Load"));
            WriteNumber(writer, "speed", Get(hw, "CPU.Clock"));
            WriteNumber(writer, "procs", p.Processes);
            WriteNumber(writer, "threads", p.Threads);
            WriteNumber(writer, "handles", p.Handles);

            string uptime = InfoService.Instance.GetValue("Uptime");
            writer.WriteString("uptime", string.IsNullOrEmpty(uptime) ? "" : uptime);
            WriteNumber(writer, "uptimeSec", Environment.TickCount64 / 1000);

            WriteNumber(writer, "temp", Get(hw, "CPU.Temp"));
            WriteNumber(writer, "power", Get(hw, "CPU.Power"));
            WriteNumber(writer, "voltage", Get(hw, "CPU.Voltage"));
            WriteNumber(writer, "fan", Get(hw, "CPU.Fan"));
            WriteNumber(writer, "pump", Get(hw, "CPU.Pump"));
            writer.WriteEndObject();
        }

        // =========================================================
        // 内存
        // =========================================================
        private static void WriteMemory(Utf8JsonWriter writer, HardwareMonitor? hw, TaskManagerInfoService info)
        {
            var s = info.Memory;
            var d = info.GetMemoryDynamic();

            writer.WriteStartObject("mem");
            WriteNumber(writer, "total", d.TotalGB);
            WriteNumber(writer, "inuse", d.InUseGB);
            WriteNumber(writer, "avail", d.AvailableGB);
            WriteNumber(writer, "committed", d.CommittedGB);
            WriteNumber(writer, "commitLimit", d.CommitLimitGB);
            WriteNumber(writer, "cached", d.CachedGB);
            WriteNumber(writer, "pagedPool", d.PagedPoolMB);
            WriteNumber(writer, "nonPagedPool", d.NonPagedPoolMB);
            WriteNumber(writer, "modified", d.ModifiedGB);
            WriteNumber(writer, "standby", d.StandbyGB);
            WriteNumber(writer, "free", d.FreeGB);

            WriteNumber(writer, "load", Get(hw, "MEM.Load"));
            WriteNumber(writer, "speed", s.SpeedMHz);
            WriteNumber(writer, "slotsUsed", s.SlotsUsed);
            WriteNumber(writer, "slotsTotal", s.SlotsTotal);
            writer.WriteString("form", s.FormFactor ?? "");
            WriteNumber(writer, "reserved", s.HardwareReservedGB);
            WriteNumber(writer, "temp", Get(hw, "MEM.Temp"));
            writer.WriteEndObject();
        }

        // =========================================================
        // 磁盘（自动识别全部物理磁盘）
        // =========================================================
        private static void WriteDisks(Utf8JsonWriter writer, HardwareMonitor? hw, TaskManagerInfoService info)
        {
            var topology = info.DiskTopology;
            string systemRoot = "";
            try { systemRoot = Path.GetPathRoot(Environment.SystemDirectory) ?? ""; } catch { }
            string systemLetter = systemRoot.TrimEnd('\\').ToUpperInvariant();

            var entries = new List<DiskEntry>();

            if (topology.Count > 0)
            {
                foreach (var item in topology)
                {
                    var lhm = FindStorageHardware(hw, item.Model);
                    entries.Add(new DiskEntry
                    {
                        Index = item.Index,
                        Name = string.IsNullOrEmpty(item.Model) ? (lhm?.Name ?? "") : item.Model,
                        Letters = item.Letters,
                        Lhm = lhm
                    });
                }
            }
            else
            {
                int i = 0;
                foreach (var lhm in ListHardware(hw, h => h.HardwareType == HardwareType.Storage))
                {
                    entries.Add(new DiskEntry { Index = i++, Name = lhm.Name, Letters = new List<string>(), Lhm = lhm });
                }
            }

            writer.WriteStartArray("disks");

            foreach (var entry in entries)
            {
                writer.WriteStartObject();
                writer.WriteString("id", "disk" + entry.Index);
                WriteNumber(writer, "index", entry.Index);
                writer.WriteString("name", entry.Name ?? "");

                string letter = entry.Letters.FirstOrDefault() ?? "";
                writer.WriteString("letter", letter);
                writer.WriteString("label", letter.Length > 0 ? letter : "");

                // 容量 / 已格式化（取首个盘符）
                double? capacity = null, formatted = null;
                if (letter.Length > 0)
                {
                    try
                    {
                        var drive = new DriveInfo(letter);
                        if (drive.IsReady)
                        {
                            capacity = drive.TotalSize / 1073741824.0;
                            formatted = (drive.TotalSize - drive.TotalFreeSpace) / 1073741824.0;
                        }
                    }
                    catch { }
                }
                WriteNumber(writer, "capacity", capacity);
                WriteNumber(writer, "formatted", formatted);

                bool isSystem = letter.Length > 0 && letter.Equals(systemLetter, StringComparison.OrdinalIgnoreCase);
                writer.WriteBoolean("system", isSystem);
                writer.WriteBoolean("pagefile", isSystem && info.Disk.HasPageFileOnSystem);
                writer.WriteString("type", DiskType(entry.Name));

                // LHM 传感器（注意：Storage 的 Load 是「已用空间」，不能当活动时间）
                double? read = null, write = null, temp = null;
                if (entry.Lhm != null)
                {
                    lock (hw!.SyncLock)
                    {
                        foreach (var sensor in entry.Lhm.Sensors)
                        {
                            if (sensor.Value == null) continue;
                            float v = sensor.Value.Value;
                            if (float.IsNaN(v) || float.IsInfinity(v)) continue;

                            if (sensor.SensorType != SensorType.Throughput) continue;

                            string name = sensor.Name ?? "";
                            if (Contains(name, "read")) read = v;
                            else if (Contains(name, "write")) write = v;
                        }

                        var tempSensor = DiskManager.FindBestTempSensor(entry.Lhm);
                        if (tempSensor?.Value != null) temp = tempSensor.Value.Value;
                    }
                }

                // 活动时间 = 100 - 空闲时间，取自 PhysicalDisk 性能计数器（与任务管理器口径一致）
                double? active = info.GetDiskActivePercent(entry.Index);

                WriteNumber(writer, "active", active);
                WriteNumber(writer, "read", read);
                WriteNumber(writer, "write", write);
                WriteNumber(writer, "resp", info.GetDiskResponseMs(entry.Index));
                WriteNumber(writer, "temp", temp);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        }

        private sealed class DiskEntry
        {
            public int Index;
            public string Name = "";
            public List<string> Letters = new();
            public IHardware? Lhm;
        }

        private static string DiskType(string model)
        {
            if (string.IsNullOrEmpty(model)) return "";
            bool nvme = Contains(model, "nvme");
            if (DiskManager.IsHddName(model)) return "HDD";
            return nvme ? "SSD (NVMe)" : "SSD";
        }

        private static IHardware? FindStorageHardware(HardwareMonitor? hw, string model)
        {
            var list = ListHardware(hw, h => h.HardwareType == HardwareType.Storage);
            if (list.Count == 0) return null;
            if (string.IsNullOrEmpty(model)) return list[0];

            return list.FirstOrDefault(h => h.Name.Equals(model, StringComparison.OrdinalIgnoreCase))
                   ?? list.FirstOrDefault(h => Contains(h.Name, model) || Contains(model, h.Name))
                   ?? list[0];
        }

        // =========================================================
        // 网络（自动识别全部网卡）
        // =========================================================
        private static void WriteNetworks(Utf8JsonWriter writer, HardwareMonitor? hw, TaskManagerInfoService info)
        {
            var nics = info.Nics;
            var lhmNets = ListHardware(hw, h => h.HardwareType == HardwareType.Network);

            var entries = new List<(TaskManagerInfoService.NicInfo? Nic, IHardware? Lhm, string Name)>();

            foreach (var nic in nics)
            {
                var lhm = lhmNets.FirstOrDefault(h =>
                    h.Name.Equals(nic.Description, StringComparison.OrdinalIgnoreCase) ||
                    h.Name.Equals(nic.Name, StringComparison.OrdinalIgnoreCase) ||
                    Contains(h.Name, nic.Description) || Contains(nic.Description, h.Name));

                entries.Add((nic, lhm, nic.Name));
            }

            // .NET 没枚举到但 LHM 有的网卡也补上
            foreach (var lhm in lhmNets)
            {
                if (entries.Any(e => ReferenceEquals(e.Lhm, lhm))) continue;
                entries.Add((null, lhm, lhm.Name));
            }

            writer.WriteStartArray("nets");

            int index = 0;
            foreach (var entry in entries)
            {
                writer.WriteStartObject();
                writer.WriteString("id", "net" + index);
                WriteNumber(writer, "index", index);
                index++;

                writer.WriteString("name", entry.Name ?? "");
                writer.WriteString("desc", entry.Nic?.Description ?? entry.Lhm?.Name ?? "");
                writer.WriteString("type", entry.Nic?.ConnectionType ?? "Ethernet");
                writer.WriteString("ssid", entry.Nic?.Ssid ?? "");
                writer.WriteString("host", SafeHostName());
                WriteNumber(writer, "signal", entry.Nic?.SignalQuality);
                writer.WriteString("ipv4", entry.Nic?.IPv4 ?? "");
                writer.WriteString("ipv6", entry.Nic?.IPv6 ?? "");
                long? link = (entry.Nic != null && entry.Nic.Speed > 0) ? entry.Nic.Speed : (long?)null;
                WriteNumber(writer, "link", link);

                double? up = null, down = null;
                if (entry.Lhm != null)
                {
                    lock (hw!.SyncLock)
                    {
                        foreach (var sensor in entry.Lhm.Sensors)
                        {
                            if (sensor.SensorType != SensorType.Throughput || sensor.Value == null) continue;
                            float v = sensor.Value.Value;
                            if (float.IsNaN(v) || float.IsInfinity(v)) continue;

                            string name = sensor.Name ?? "";
                            if (Contains(name, "upload") || Contains(name, "sent") || Contains(name, "up")) up = v;
                            else if (Contains(name, "download") || Contains(name, "received") || Contains(name, "down")) down = v;
                        }
                    }
                }

                WriteNumber(writer, "up", up);
                WriteNumber(writer, "down", down);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        }

        // =========================================================
        // GPU（自动识别全部显卡）
        // =========================================================
        private static void WriteGpus(Utf8JsonWriter writer, HardwareMonitor? hw, TaskManagerInfoService info)
        {
            var drivers = info.GpuDrivers;
            var meta = info.GpuMeta;
            var gpus = ListHardware(hw, HardwareScanner.IsGpuHardware);

            writer.WriteStartArray("gpus");

            int index = 0;
            foreach (var gpu in gpus)
            {
                writer.WriteStartObject();
                writer.WriteString("id", "gpu" + index);
                WriteNumber(writer, "index", index);
                index++;

                writer.WriteString("name", gpu.Name ?? "");
                writer.WriteString("driver", MatchDriver(drivers, gpu.Name));

                var gpuMeta = FindGpuMeta(meta, gpu.Name);
                writer.WriteString("driverDate", gpuMeta?.DriverDate ?? "");
                writer.WriteString("location", gpuMeta?.Location ?? "");

                // 功耗曲线量程引用软件内「校准 → 功耗上限」
                double powerMax = Settings.Load().RecordedMaxGpuPower;
                WriteNumber(writer, "powerMax", powerMax > 0 ? powerMax : 300);

                double? load = null, d3d = null, copy = null, vdec = null, venc = null, vramLoad = null;
                double? vramUsed = null, vramTotal = null, temp = null, vramTemp = null;
                double? sharedUsed = null, sharedTotal = null;
                double? clock = null, power = null, fan = null;

                lock (hw!.SyncLock)
                {
                    foreach (var sensor in gpu.Sensors)
                    {
                        float? raw = sensor.Value;
                        if (raw == null) continue;
                        float v = raw.Value;
                        if (float.IsNaN(v) || float.IsInfinity(v)) continue;

                        string name = sensor.Name ?? "";

                        switch (sensor.SensorType)
                        {
                            case SensorType.Load:
                            {
                                // 必须精确匹配：LHM 还有 "GPU Bus"/"GPU Video Engine"/"D3D JPEG Decode" 等，
                                // 用 Contains 会被它们覆盖，导致四个引擎数据错误
                                string n = name.Trim();
                                if (n.Equals("D3D 3D", StringComparison.OrdinalIgnoreCase)
                                    || n.Equals("3D", StringComparison.OrdinalIgnoreCase)) d3d = MaxOf(d3d, v);
                                else if (n.Equals("D3D Copy", StringComparison.OrdinalIgnoreCase)) copy = MaxOf(copy, v);
                                else if (n.Equals("D3D Video Decode", StringComparison.OrdinalIgnoreCase)) vdec = MaxOf(vdec, v);
                                else if (n.Equals("D3D Video Encode", StringComparison.OrdinalIgnoreCase)) venc = MaxOf(venc, v);
                                else if (n.Equals("GPU Memory", StringComparison.OrdinalIgnoreCase)) vramLoad = v;
                                else if (n.Equals("GPU Core", StringComparison.OrdinalIgnoreCase)) load = v;
                                break;
                            }

                            case SensorType.SmallData:
                            {
                                // D3D Dedicated 才是任务管理器的「专用 GPU 内存」，
                                // GPU Memory Used/Total 覆盖全部显存，只作兜底
                                string n = name.Trim();
                                if (n.Equals("D3D Dedicated Memory Used", StringComparison.OrdinalIgnoreCase)) vramUsed = v;
                                else if (n.Equals("D3D Shared Memory Used", StringComparison.OrdinalIgnoreCase)) sharedUsed = v;
                                else if (n.Equals("GPU Memory Total", StringComparison.OrdinalIgnoreCase)) vramTotal = v;
                                else if (n.Equals("GPU Memory Used", StringComparison.OrdinalIgnoreCase) && vramUsed == null) vramUsed = v;
                                break;
                            }

                            case SensorType.Temperature:
                                if (Contains(name, "memory") || Contains(name, "vram") || Contains(name, "junction"))
                                {
                                    if (vramTemp == null) vramTemp = v;
                                }
                                else if (temp == null)
                                {
                                    temp = v;
                                }
                                break;

                            case SensorType.Clock:
                                if (clock == null) clock = v;
                                break;

                            case SensorType.Power:
                                if (power == null) power = v;
                                break;

                            case SensorType.Fan:
                            case SensorType.Control:
                                if (fan == null) fan = v;
                                break;
                        }
                    }
                }

                // 厂商没有总负载传感器时，用细分负载的最大值兜底
                if (load == null)
                {
                    double[] candidates = { d3d ?? -1, copy ?? -1, vdec ?? -1, venc ?? -1 };
                    double max = candidates.Max();
                    if (max >= 0) load = max;
                }

                WriteNumber(writer, "load", load);
                WriteNumber(writer, "d3d", d3d);
                WriteNumber(writer, "copy", copy);
                WriteNumber(writer, "venc", venc);
                WriteNumber(writer, "vdec", vdec);
                WriteNumber(writer, "vramLoad", vramLoad);
                WriteNumber(writer, "vramUsed", vramUsed);
                WriteNumber(writer, "vramTotal", vramTotal);
                WriteNumber(writer, "sharedUsed", sharedUsed);
                WriteNumber(writer, "sharedTotal", sharedTotal);
                WriteNumber(writer, "temp", temp);
                WriteNumber(writer, "vramTemp", vramTemp);
                WriteNumber(writer, "clock", clock);
                WriteNumber(writer, "power", power);
                WriteNumber(writer, "fan", fan);
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        }

        private static TaskManagerInfoService.GpuMetaInfo? FindGpuMeta(
            Dictionary<string, TaskManagerInfoService.GpuMetaInfo> meta, string gpuName)
        {
            if (meta.Count == 0 || string.IsNullOrEmpty(gpuName)) return null;

            foreach (var kv in meta)
            {
                if (kv.Key.Equals(gpuName, StringComparison.OrdinalIgnoreCase)) return kv.Value;
            }
            foreach (var kv in meta)
            {
                if (Contains(kv.Key, gpuName) || Contains(gpuName, kv.Key)) return kv.Value;
            }
            return null;
        }

        private static string SafeHostName()
        {
            try { return Environment.MachineName; } catch { return ""; }
        }

        private static string MatchDriver(Dictionary<string, string> drivers, string gpuName)
        {
            if (drivers.Count == 0 || string.IsNullOrEmpty(gpuName)) return "";

            foreach (var kv in drivers)
            {
                if (kv.Key.Equals(gpuName, StringComparison.OrdinalIgnoreCase)) return kv.Value;
            }
            foreach (var kv in drivers)
            {
                if (Contains(kv.Key, gpuName) || Contains(gpuName, kv.Key)) return kv.Value;
            }
            return "";
        }

        // =========================================================
        // 辅助
        // =========================================================
        private static List<IHardware> ListHardware(HardwareMonitor? hw, Func<IHardware, bool> predicate)
        {
            var list = new List<IHardware>();
            try
            {
                if (hw == null) return list;
                lock (hw.SyncLock)
                {
                    foreach (var h in hw.ComputerInstance.Hardware)
                    {
                        if (predicate(h)) list.Add(h);
                    }
                }
            }
            catch { }
            return list;
        }

        private static bool Contains(string source, string keyword)
            => !string.IsNullOrEmpty(source) && !string.IsNullOrEmpty(keyword) &&
               source.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0;

        // 同名传感器可能有多实例（如两个 D3D Copy），取最大值
        private static double? MaxOf(double? current, float candidate)
            => current.HasValue && current.Value >= candidate ? current : candidate;

        private static double? Get(HardwareMonitor? hw, string key)
        {
            try
            {
                float? value = hw?.Get(key);
                if (!value.HasValue) return null;
                float v = value.Value;
                if (float.IsNaN(v) || float.IsInfinity(v)) return null;
                return v;
            }
            catch { return null; }
        }

        private static void WriteNumber(Utf8JsonWriter writer, string name, double? value)
        {
            if (value.HasValue && !double.IsNaN(value.Value) && !double.IsInfinity(value.Value))
                writer.WriteNumber(name, Math.Round(value.Value, 3));
            else
                writer.WriteNull(name);
        }

        private static void WriteNumber(Utf8JsonWriter writer, string name, int? value)
        {
            if (value.HasValue) writer.WriteNumber(name, value.Value);
            else writer.WriteNull(name);
        }

        private static void WriteNumber(Utf8JsonWriter writer, string name, long? value)
        {
            if (value.HasValue) writer.WriteNumber(name, value.Value);
            else writer.WriteNull(name);
        }

        private static void WriteBool(Utf8JsonWriter writer, string name, bool? value)
        {
            if (value.HasValue) writer.WriteBoolean(name, value.Value);
            else writer.WriteNull(name);
        }
    }
}
