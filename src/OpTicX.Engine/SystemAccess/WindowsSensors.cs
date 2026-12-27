using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace OpTicX.Engine.SystemAccess
{
    public class GpuSensors
    {
        public string Name;
        public double? TempC, HotspotC, FanPercent, FanRpm, PowerW, CoreMhz, MemMhz, LoadPercent;
        /// <summary>What holds the clock back right now, as NVIDIA's bits (nvmlClocksEventReasons). Null = not told.</summary>
        public ulong? HeldBackBy;
        public long? VramUsedBytes, VramTotalBytes;
    }

    public class DiskSensors { public string Name; public double? TempC, WearPercent; }

    public class SensorSnapshot
    {
        public double? CpuMhz, CpuTempC;
        /// <summary>The temperature came from the board's thermal zone, not the processor's own sensor: approximate.</summary>
        public bool CpuTempFromBoard;
        public List<GpuSensors> Gpus = new List<GpuSensors>();
        /// <summary>Afterburner's own block, when it is open (AfterburnerMonitoring.Gpu reads it). Valid until the next read.</summary>
        public byte[] Afterburner;
        public List<DiskSensors> Disks = new List<DiskSensors>();
    }

    /// <summary>
    /// The board's thermal zones. Many desktop boards publish one that is not a sensor: the same number for ever, whatever the processor does.
    /// Without a battery a zone counts only once it has moved.
    /// </summary>
    public class BoardZones
    {
        readonly bool _laptop;
        readonly Dictionary<string, double> _first = new Dictionary<string, double>();
        readonly HashSet<string> _real = new HashSet<string>();
        public BoardZones(bool laptop) { _laptop = laptop; }

        /// <summary>The hottest zone that can be believed, in °C.</summary>
        public double? Hottest(IEnumerable<KeyValuePair<string, double>> zones)
        {
            double? best = null;
            foreach (var z in zones)
            {
                if (!(z.Value > 5 && z.Value < 125)) continue;
                if (!_first.TryGetValue(z.Key, out var first)) _first[z.Key] = first = z.Value;
                if (Math.Abs(z.Value - first) >= 0.9) _real.Add(z.Key); // they move in whole degrees
                if ((_laptop || _real.Contains(z.Key)) && !(best >= z.Value)) best = Math.Round(z.Value, 1);
            }
            return best;
        }
    }

    public interface ISensorReader { SensorSnapshot Read(); }

    /// <summary>
    /// Read-only sensors from what Windows and the graphics drivers already ship: no extra driver, nothing written.
    /// CPU clock (performance counter), CPU temperature (Afterburner, the AMD driver on a Ryzen with graphics, or ACPI thermal zones, often only on laptops),
    /// NVIDIA (nvml.dll from the driver), AMD (atiadlxx.dll from the driver), disks (Windows storage WMI, every 30 s).
    /// A missing source stays null; each one fails on its own.
    /// </summary>
    public class WindowsSensors : ISensorReader, IDisposable
    {
        static readonly TimeSpan DiskEvery = TimeSpan.FromSeconds(30), Retry = TimeSpan.FromMinutes(1);
        readonly object _gate = new object();
        PerformanceCounter _perf;
        List<PerformanceCounter> _zones;
        double _baseMhz = -1;
        DateTime _cpuFailed = DateTime.MinValue, _zonesFailed = DateTime.MinValue, _disksAt = DateTime.MinValue;
        List<DiskSensors> _disks = new List<DiskSensors>();
        Nvml _nvml; bool _nvmlTried;
        byte[] _mahm;
        bool _precise = true;
        Adl _adl; bool _adlTried;
        readonly BoardZones _believable = new BoardZones(SystemInfo.DetectLaptop());

        public SensorSnapshot Read()
        {
            lock (_gate)
            {
                var s = new SensorSnapshot { CpuMhz = CpuMhz() };
                _mahm = AfterburnerMonitoring.TryRead(_mahm);
                s.Afterburner = _mahm;
                s.CpuTempC = AfterburnerMonitoring.CpuTemp(_mahm);
                if (!_nvmlTried) { _nvmlTried = true; _nvml = Nvml.TryOpen(); }
                if (_nvml != null) try { s.Gpus.AddRange(_nvml.Read()); } catch { _nvml.Dispose(); _nvml = null; }
                if (!_adlTried) { _adlTried = true; _adl = Adl.TryOpen(); }
                if (_adl != null) try { s.Gpus.AddRange(_adl.Read()); } catch { _adl.Dispose(); _adl = null; }
                if (s.CpuTempC == null) s.CpuTempC = _adl?.CpuTempC;
                if (s.CpuTempC == null) { s.CpuTempC = CpuTemp(); s.CpuTempFromBoard = s.CpuTempC != null; }
                if (DateTime.UtcNow - _disksAt >= DiskEvery) { _disksAt = DateTime.UtcNow; _disks = ReadDisks(); }
                s.Disks.AddRange(_disks);
                return s;
            }
        }

        double? CpuMhz()
        {
            if (_baseMhz < 0)
            {
                try { _baseMhz = Convert.ToDouble(Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "~MHz", 0)); }
                catch { _baseMhz = 0; }
            }
            if (_baseMhz <= 0) return null;
            if (_perf == null)
            {
                if (DateTime.UtcNow - _cpuFailed < Retry) return null;
                try { _perf = new PerformanceCounter("Processor Information", "% Processor Performance", "_Total", true); _perf.NextValue(); }
                catch { _cpuFailed = DateTime.UtcNow; return null; }
            }
            try { var p = _perf.NextValue(); return p > 0 && p < 1000 ? Math.Round(_baseMhz * p / 100) : (double?)null; }
            catch { _perf.Dispose(); _perf = null; _cpuFailed = DateTime.UtcNow; return null; }
        }

        double? CpuTemp()
        {
            if (_zones == null)
            {
                if (DateTime.UtcNow - _zonesFailed < Retry) return null;
                try
                {
                    // Tenths of a kelvin where Windows has it (10 and later); whole kelvin otherwise.
                    var cat = new PerformanceCounterCategory("Thermal Zone Information");
                    _precise = cat.CounterExists("High Precision Temperature");
                    _zones = cat.GetInstanceNames().Select(n => new PerformanceCounter("Thermal Zone Information", _precise ? "High Precision Temperature" : "Temperature", n, true)).ToList();
                }
                catch { _zonesFailed = DateTime.UtcNow; return null; }
            }
            var now = new List<KeyValuePair<string, double>>();
            foreach (var z in _zones)
                try { now.Add(new KeyValuePair<string, double>(z.InstanceName, z.NextValue() / (_precise ? 10 : 1) - 273.15)); } // kelvin
                catch { }
            return _believable.Hottest(now);
        }

        static List<DiskSensors> ReadDisks()
        {
            var list = new List<DiskSensors>();
            try
            {
                var scope = new ManagementScope(@"\\.\root\Microsoft\Windows\Storage");
                var names = new Dictionary<string, string>();
                using (var q = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT DeviceId, FriendlyName FROM MSFT_PhysicalDisk")))
                    foreach (ManagementObject o in q.Get()) using (o) names[Convert.ToString(o["DeviceId"])] = Convert.ToString(o["FriendlyName"]);
                using (var q = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT DeviceId, Temperature, Wear FROM MSFT_StorageReliabilityCounter")))
                    foreach (ManagementObject o in q.Get())
                        using (o)
                        {
                            var id = Convert.ToString(o["DeviceId"]);
                            var t = o["Temperature"] == null ? (double?)null : Convert.ToDouble(o["Temperature"]);
                            var w = o["Wear"] == null ? (double?)null : Convert.ToDouble(o["Wear"]);
                            list.Add(new DiskSensors
                            {
                                Name = names.TryGetValue(id, out var n) && !string.IsNullOrWhiteSpace(n) ? n.Trim() : "Disk " + id,
                                TempC = t > 0 && t < 120 ? t : null,
                                WearPercent = w >= 0 && w <= 100 ? w : null,
                            });
                        }
            }
            catch { } // needs admin and the storage provider; missing = no disk sensors
            return list;
        }

        public void Dispose()
        {
            lock (_gate)
            {
                _perf?.Dispose(); _perf = null;
                if (_zones != null) foreach (var z in _zones) z.Dispose();
                _zones = null;
                _nvml?.Dispose(); _nvml = null;
                _adl?.Dispose(); _adl = null;
            }
        }

        // Loads a driver DLL only from its known folder, never from the search path (the app runs elevated).
        static bool LoadFrom(params string[] paths)
        {
            foreach (var p in paths)
                if (!string.IsNullOrEmpty(p) && File.Exists(p) && LoadLibraryExW(p, IntPtr.Zero, 0x900) != IntPtr.Zero) return true;
            return false;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr LoadLibraryExW(string path, IntPtr file, uint flags);

        static string Sys32(string f) => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), f);

        /// <summary>NVIDIA Management Library, shipped with every NVIDIA driver.</summary>
        sealed class Nvml : IDisposable
        {
            [StructLayout(LayoutKind.Sequential)] struct Util { public uint Gpu, Memory; }
            [StructLayout(LayoutKind.Sequential)] struct Mem { public ulong Total, Free, Used; }
            [DllImport("nvml.dll")] static extern int nvmlInit_v2();
            [DllImport("nvml.dll")] static extern int nvmlShutdown();
            [DllImport("nvml.dll")] static extern int nvmlDeviceGetCount_v2(out uint count);
            [DllImport("nvml.dll")] static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr dev);
            [DllImport("nvml.dll", CharSet = CharSet.Ansi)] static extern int nvmlDeviceGetName(IntPtr dev, StringBuilder name, uint len);
            [DllImport("nvml.dll")] static extern int nvmlDeviceGetTemperature(IntPtr dev, int sensor, out uint t);
            [DllImport("nvml.dll")] static extern int nvmlDeviceGetFanSpeed(IntPtr dev, out uint pct);
            [DllImport("nvml.dll")] static extern int nvmlDeviceGetPowerUsage(IntPtr dev, out uint mw);
            [DllImport("nvml.dll")] static extern int nvmlDeviceGetClockInfo(IntPtr dev, int type, out uint mhz);
            [DllImport("nvml.dll")] static extern int nvmlDeviceGetUtilizationRates(IntPtr dev, out Util u);
            [DllImport("nvml.dll")] static extern int nvmlDeviceGetCurrentClocksThrottleReasons(IntPtr dev, out ulong bits);
            [DllImport("nvml.dll")] static extern int nvmlDeviceGetMemoryInfo(IntPtr dev, out Mem m);

            public static Nvml TryOpen()
            {
                try
                {
                    var pf = Environment.GetEnvironmentVariable("ProgramW6432") ?? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                    if (!LoadFrom(Sys32("nvml.dll"), Path.Combine(pf, @"NVIDIA Corporation\NVSMI\nvml.dll"))) return null;
                    return nvmlInit_v2() == 0 ? new Nvml() : null;
                }
                catch { return null; }
            }

            public IEnumerable<GpuSensors> Read()
            {
                if (nvmlDeviceGetCount_v2(out var n) != 0) yield break;
                for (uint i = 0; i < n && i < 16; i++)
                {
                    if (nvmlDeviceGetHandleByIndex_v2(i, out var d) != 0) continue;
                    var g = new GpuSensors();
                    var sb = new StringBuilder(96);
                    g.Name = nvmlDeviceGetName(d, sb, 96) == 0 ? sb.ToString() : "NVIDIA";
                    if (nvmlDeviceGetTemperature(d, 0, out var t) == 0) g.TempC = t;
                    if (nvmlDeviceGetFanSpeed(d, out var f) == 0) g.FanPercent = f;
                    if (nvmlDeviceGetPowerUsage(d, out var mw) == 0) g.PowerW = Math.Round(mw / 1000.0);
                    if (nvmlDeviceGetClockInfo(d, 0, out var c) == 0) g.CoreMhz = c; // graphics
                    if (nvmlDeviceGetClockInfo(d, 2, out var m) == 0) g.MemMhz = m; // memory
                    if (nvmlDeviceGetUtilizationRates(d, out var u) == 0) g.LoadPercent = u.Gpu;
                    try { if (nvmlDeviceGetCurrentClocksThrottleReasons(d, out var held) == 0) g.HeldBackBy = held; } catch (EntryPointNotFoundException) { }
                    if (nvmlDeviceGetMemoryInfo(d, out var mem) == 0) { g.VramUsedBytes = (long)mem.Used; g.VramTotalBytes = (long)mem.Total; }
                    yield return g;
                }
            }

            public void Dispose() { try { nvmlShutdown(); } catch { } }
        }

        /// <summary>AMD Display Library, shipped with every AMD driver. Reads the PM log sensors (RDNA and newer), or Overdrive 5 on the cards before.</summary>
        sealed class Adl : IDisposable
        {
            delegate IntPtr Alloc(int size);
            static readonly Alloc AllocKeep = s => Marshal.AllocCoTaskMem(s); // ADL keeps this pointer: never collected
            // ADLSensorType indexes from the ADL SDK (adl_defines.h).
            const int GfxClk = 1, MemClk = 2, TempEdge = 8, FanRpm = 14, FanPct = 15, Activity = 19, AsicPower = 23, Hotspot = 27, TempGfx = 28, TempCpu = 32;

            [StructLayout(LayoutKind.Sequential)] struct Sensor { public int Supported, Value; }
            [StructLayout(LayoutKind.Sequential)]
            struct PmLog { public int Size; [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256)] public Sensor[] Sensors; }
            [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
            struct AdapterInfo
            {
                public int Size, AdapterIndex;
                [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Udid;
                public int BusNumber, DeviceNumber, FunctionNumber, VendorId;
                [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string AdapterName;
                [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string DisplayName;
                public int Present, Exist;
                [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string DriverPath;
                [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string DriverPathExt;
                [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string PnpString;
                public int OsDisplayIndex;
            }

            [DllImport("atiadlxx.dll")] static extern int ADL2_Main_Control_Create(Alloc alloc, int connectedOnly, out IntPtr ctx);
            [DllImport("atiadlxx.dll")] static extern int ADL2_Main_Control_Destroy(IntPtr ctx);
            [DllImport("atiadlxx.dll")] static extern int ADL2_Adapter_NumberOfAdapters_Get(IntPtr ctx, out int n);
            [DllImport("atiadlxx.dll")] static extern int ADL2_Adapter_AdapterInfo_Get(IntPtr ctx, IntPtr info, int size);
            [DllImport("atiadlxx.dll")] static extern int ADL2_New_QueryPMLogData_Get(IntPtr ctx, int adapter, ref PmLog log);

            [StructLayout(LayoutKind.Sequential)] struct Od5Temperature { public int Size, MilliC; }
            [StructLayout(LayoutKind.Sequential)] struct Od5Activity { public int Size, Engine10Khz, Memory10Khz, Vddc, Percent, Level, BusSpeed, BusLanes, MaxBusLanes, Reserved; }
            [DllImport("atiadlxx.dll")] static extern int ADL2_Overdrive5_Temperature_Get(IntPtr ctx, int adapter, int controller, ref Od5Temperature t);
            [DllImport("atiadlxx.dll")] static extern int ADL2_Overdrive5_CurrentActivity_Get(IntPtr ctx, int adapter, ref Od5Activity a);

            /// <summary>A Ryzen with graphics: the driver also reads the processor.</summary>
            public double? CpuTempC { get; private set; }

            readonly IntPtr ctx;
            readonly List<KeyValuePair<int, string>> adapters = new List<KeyValuePair<int, string>>();
            Adl(IntPtr c) { ctx = c; }

            public static Adl TryOpen()
            {
                try
                {
                    if (!LoadFrom(Sys32("atiadlxx.dll"))) return null;
                    if (ADL2_Main_Control_Create(AllocKeep, 1, out var c) != 0) return null;
                    var a = new Adl(c);
                    if (ADL2_Adapter_NumberOfAdapters_Get(c, out var n) != 0 || n <= 0 || n > 64) { a.Dispose(); return null; }
                    var size = Marshal.SizeOf(typeof(AdapterInfo));
                    var buf = Marshal.AllocHGlobal(size * n);
                    try
                    {
                        if (ADL2_Adapter_AdapterInfo_Get(c, buf, size * n) != 0) { a.Dispose(); return null; }
                        var buses = new HashSet<int>();
                        for (var i = 0; i < n; i++)
                        {
                            var info = (AdapterInfo)Marshal.PtrToStructure(buf + i * size, typeof(AdapterInfo));
                            // One entry per display output: keep one per physical card (bus number), AMD only.
                            if ((info.VendorId == 1002 || info.VendorId == 0x1002) && info.Present != 0 && buses.Add(info.BusNumber))
                                a.adapters.Add(new KeyValuePair<int, string>(info.AdapterIndex, info.AdapterName));
                        }
                    }
                    finally { Marshal.FreeHGlobal(buf); }
                    return a;
                }
                catch { return null; }
            }

            public IEnumerable<GpuSensors> Read()
            {
                CpuTempC = null;
                foreach (var a in adapters)
                {
                    var log = new PmLog { Size = Marshal.SizeOf(typeof(PmLog)), Sensors = new Sensor[256] };
                    if (ADL2_New_QueryPMLogData_Get(ctx, a.Key, ref log) != 0) { var old = Older(a.Key, a.Value); if (old != null) yield return old; continue; }
                    double? V(int k) => log.Sensors[k].Supported != 0 ? log.Sensors[k].Value : (double?)null;
                    CpuTempC = CpuTempC ?? Degrees(V(TempCpu));
                    yield return new GpuSensors
                    {
                        Name = a.Value?.Trim(), TempC = Degrees(V(TempEdge)) ?? Degrees(V(TempGfx)), HotspotC = V(Hotspot), FanRpm = V(FanRpm), FanPercent = V(FanPct),
                        PowerW = V(AsicPower), CoreMhz = V(GfxClk), MemMhz = V(MemClk), LoadPercent = V(Activity),
                    };
                }
            }

            static double? Degrees(double? v) => v > 0 && v < 125 ? v : null;

            /// <summary>Cards before RDNA and most integrated ones. Null = the driver tells nothing.</summary>
            GpuSensors Older(int adapter, string name)
            {
                try
                {
                    var t = new Od5Temperature { Size = Marshal.SizeOf(typeof(Od5Temperature)) };
                    var hasT = ADL2_Overdrive5_Temperature_Get(ctx, adapter, 0, ref t) == 0;
                    var u = new Od5Activity { Size = Marshal.SizeOf(typeof(Od5Activity)) };
                    var hasU = ADL2_Overdrive5_CurrentActivity_Get(ctx, adapter, ref u) == 0;
                    if (!hasT && !hasU) return null;
                    double? Mhz(int v) => hasU && v > 0 ? Math.Round(v / 100.0) : (double?)null;
                    return new GpuSensors
                    {
                        Name = name?.Trim(), TempC = hasT ? Degrees(t.MilliC / 1000.0) : null, CoreMhz = Mhz(u.Engine10Khz), MemMhz = Mhz(u.Memory10Khz),
                        LoadPercent = hasU ? Math.Max(0, Math.Min(100, u.Percent)) : (double?)null,
                    };
                }
                catch (EntryPointNotFoundException) { return null; }
            }

            public void Dispose() { try { ADL2_Main_Control_Destroy(ctx); } catch { } }
        }
    }
}
