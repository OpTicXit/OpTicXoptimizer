using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;

namespace OpTicX.Engine.SystemAccess
{
    /// <summary>Read-only Windows counters. Counters are created once and reused; a failing one is not retried for a minute.</summary>
    public class WindowsCounters : ILiveCounters, IDisposable
    {
        private static readonly TimeSpan Retry = TimeSpan.FromMinutes(1);
        private static readonly TimeSpan GpuRescan = TimeSpan.FromSeconds(10);

        private readonly object _gate = new object();
        private ulong _idle, _total;
        private readonly Dictionary<string, PerformanceCounter> _gpu = new Dictionary<string, PerformanceCounter>();
        private DateTime _gpuScanned = DateTime.MinValue;
        private DateTime _gpuFailed = DateTime.MinValue;

        /// <summary>
        /// The time the processor was busy since the last call, like Afterburner and today's Task Manager. "% Processor Utility" also counts how far it is
        /// over its base clock: on a processor that boosts high it said 46 with 26 in use, and 100 long before it was full. Null the first time.
        /// </summary>
        public double? CpuPercent()
        {
            lock (_gate)
            {
                if (!GetSystemTimes(out var idle, out var kernel, out var user)) return null;
                var total = kernel + user; // the kernel time already has the idle time in it
                var busy = _total == 0 ? null : Busy(idle - _idle, total - _total);
                _idle = idle; _total = total;
                return busy;
            }
        }

        public static double? Busy(ulong idle, ulong total) => total == 0 || idle > total ? (double?)null : 100.0 * (total - idle) / total;

        public double? GpuPercent()
        {
            lock (_gate)
            {
                if (DateTime.UtcNow - _gpuFailed < Retry) return null;
                try
                {
                    if (DateTime.UtcNow - _gpuScanned >= GpuRescan) Rescan();
                    if (_gpu.Count == 0) return null;
                    var values = new List<KeyValuePair<string, double>>();
                    List<string> dead = null;
                    foreach (var kv in _gpu)
                    {
                        try { var v = kv.Value.NextValue(); if (!float.IsNaN(v)) values.Add(new KeyValuePair<string, double>(kv.Key, v)); }
                        catch { (dead ?? (dead = new List<string>())).Add(kv.Key); } // that process ended; drop only it
                    }
                    if (dead != null) foreach (var k in dead) { _gpu[k].Dispose(); _gpu.Remove(k); }
                    return Busiest(values);
                }
                catch
                {
                    foreach (var c in _gpu.Values) c.Dispose();
                    _gpu.Clear();
                    _gpuFailed = DateTime.UtcNow;
                    return null;
                }
            }
        }

        static readonly System.Text.RegularExpressions.Regex Engine = new System.Text.RegularExpressions.Regex(@"luid_(\w+?)_phys_(\d+)_eng_(\d+)_engtype_(\w+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        /// <summary>
        /// Like Task Manager: each engine adds up its processes, a graphics chip is as busy as its busiest engine,
        /// and the reading is the busiest chip. Adding all chips together counted the integrated and the dedicated one as one.
        /// </summary>
        public static double Busiest(IEnumerable<KeyValuePair<string, double>> instances)
        {
            var engines = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            foreach (var i in instances)
            {
                var m = Engine.Match(i.Key);
                if (!m.Success) continue;
                var key = m.Groups[1].Value + "|" + m.Groups[2].Value + "|" + m.Groups[3].Value;
                engines[key] = (engines.TryGetValue(key, out var v) ? v : 0) + i.Value;
            }
            return engines.Count == 0 ? 0 : Math.Min(100, Math.Max(0, engines.Values.Max()));
        }

        public void Dispose()
        {
            lock (_gate)
            {
                foreach (var c in _gpu.Values) c.Dispose();
                _gpu.Clear();
                _gpuScanned = DateTime.MinValue;
            }
        }

        public long? AvailableRamBytes()
        {
            try
            {
                var m = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX)) };
                return GlobalMemoryStatusEx(ref m) ? (long)m.ullAvailPhys : (long?)null;
            }
            catch { return null; }
        }

        private void Rescan()
        {
            _gpuScanned = DateTime.UtcNow;
            // No GPU Engine category (old Windows or driver) throws here: handled by the caller as a failure.
            var names = new PerformanceCounterCategory("GPU Engine").GetInstanceNames()
                .Where(n => n.IndexOf("engtype_3D", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("engtype_Compute", StringComparison.OrdinalIgnoreCase) >= 0
                    || n.IndexOf("engtype_Video", StringComparison.OrdinalIgnoreCase) >= 0).ToList(); // what games, CUDA and video use; copy engines only move data
            foreach (var gone in _gpu.Keys.Where(k => !names.Contains(k)).ToList())
            { _gpu[gone].Dispose(); _gpu.Remove(gone); }
            foreach (var n in names)
                if (!_gpu.ContainsKey(n))
                {
                    try { _gpu[n] = Create("GPU Engine", "Utilization Percentage", n); } catch { /* process ended meanwhile */ }
                }
        }

        private static PerformanceCounter Create(string category, string counter, string instance)
        {
            var c = new PerformanceCounter(category, counter, instance, true);
            c.NextValue(); // first read is always 0; prime it
            return c;
        }

        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);

        [StructLayout(LayoutKind.Sequential)]
        private struct MEMORYSTATUSEX
        {
            public uint dwLength, dwMemoryLoad;
            public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);
    }
}
