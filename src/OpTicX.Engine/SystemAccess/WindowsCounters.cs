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
        private PerformanceCounter _cpu;
        private DateTime _cpuFailed = DateTime.MinValue;
        private readonly Dictionary<string, PerformanceCounter> _gpu = new Dictionary<string, PerformanceCounter>();
        private DateTime _gpuScanned = DateTime.MinValue;
        private DateTime _gpuFailed = DateTime.MinValue;

        public double? CpuPercent()
        {
            lock (_gate)
            {
                if (_cpu == null)
                {
                    if (DateTime.UtcNow - _cpuFailed < Retry) return null;
                    try { _cpu = Create("Processor Information", "% Processor Utility", "_Total"); }
                    catch
                    {
                        try { _cpu = Create("Processor", "% Processor Time", "_Total"); }
                        catch { _cpuFailed = DateTime.UtcNow; return null; }
                    }
                }
                try { return Clamp(_cpu.NextValue()); }
                catch { _cpu.Dispose(); _cpu = null; _cpuFailed = DateTime.UtcNow; return null; }
            }
        }

        public double? GpuPercent()
        {
            lock (_gate)
            {
                if (DateTime.UtcNow - _gpuFailed < Retry) return null;
                try
                {
                    if (DateTime.UtcNow - _gpuScanned >= GpuRescan) Rescan();
                    if (_gpu.Count == 0) return null;
                    double sum = 0;
                    List<string> dead = null;
                    foreach (var kv in _gpu)
                    {
                        try { var v = kv.Value.NextValue(); if (!double.IsNaN(v)) sum += v; }
                        catch { (dead ?? (dead = new List<string>())).Add(kv.Key); } // that process ended; drop only it
                    }
                    if (dead != null) foreach (var k in dead) { _gpu[k].Dispose(); _gpu.Remove(k); }
                    return Math.Min(100, Math.Max(0, sum));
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

        private static double? Clamp(float v)
        {
            return float.IsNaN(v) || float.IsInfinity(v) ? (double?)null : Math.Min(100, Math.Max(0, v));
        }

        public void Dispose()
        {
            lock (_gate)
            {
                if (_cpu != null) { _cpu.Dispose(); _cpu = null; }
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
                .Where(n => n.IndexOf("engtype_3D", StringComparison.OrdinalIgnoreCase) >= 0).ToList();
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
