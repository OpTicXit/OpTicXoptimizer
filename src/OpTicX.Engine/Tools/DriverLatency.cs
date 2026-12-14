using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Tools
{
    /// <summary>What one driver did during the measurement.</summary>
    public class DriverTime
    {
        public string File = "", Description = "", Company = "";
        public int Count;
        /// <summary>How many times it passed the warning limit.</summary>
        public int Long;
        public double WorstMs, TotalMs;
        public string Kind => DriverLatency.KindOf(File);
    }

    public class DriverReport
    {
        public DateTime At;
        public bool Lost;
        public IReadOnlyList<DriverTime> Drivers = new DriverTime[0]; // slowest first
    }

    /// <summary>Finds the driver that holds a processor for too long: the usual cause of stutter and crackling sound that no setting fixes.</summary>
    public class DriverLatency
    {
        public const int RunSeconds = 60;
        // Microsoft asks drivers to stay under 0.1 ms. These are our own, looser limits: where it starts to be worth looking at, and where it can be heard or felt.
        public const double WarnMs = 0.5, BadMs = 1;

        public IRoutineTrace Trace;
        public Action<int> Wait; // ms
        public Func<string, KeyValuePair<string, string>> Describe; // file -> description, company

        public static DriverLatency FromWindows() => new DriverLatency { Trace = new RoutineTrace(), Wait = Thread.Sleep, Describe = FromFile };

        class Stats { public int Count, Long; public double Total, Worst; }

        public DriverReport Measure()
        {
            var drivers = Trace.Drivers().OrderBy(d => d.Key).ToList();
            if (drivers.Count == 0) throw new InvalidOperationException("no drivers");
            // Added up as they come: there can be tens of thousands a second.
            var byRoutine = new Dictionary<ulong, Stats>();
            int lost;
            Trace.Start((routine, us) =>
            {
                lock (byRoutine)
                {
                    if (!byRoutine.TryGetValue(routine, out var s)) byRoutine[routine] = s = new Stats();
                    var ms = us / 1000;
                    s.Count++; s.Total += ms;
                    if (ms > s.Worst) s.Worst = ms;
                    if (ms > WarnMs) s.Long++;
                }
            });
            try { Wait(RunSeconds * 1000); }
            finally { lost = Trace.Stop(); }
            var report = new DriverReport { At = DateTime.Now, Lost = lost > 0 };
            lock (byRoutine)
                report.Drivers = byRoutine.GroupBy(r => Owner(drivers, r.Key)).Select(g =>
                {
                    var about = g.Key == "" ? default(KeyValuePair<string, string>) : Describe(g.Key);
                    return new DriverTime
                    {
                        File = g.Key == "" ? "" : Path.GetFileName(g.Key), Description = about.Key ?? "", Company = about.Value ?? "",
                        Count = g.Sum(r => r.Value.Count), Long = g.Sum(r => r.Value.Long), TotalMs = g.Sum(r => r.Value.Total), WorstMs = g.Max(r => r.Value.Worst),
                    };
                }).OrderByDescending(d => d.WorstMs).ToList();
            return report;
        }

        // shortcut: the last driver that starts before the address, without checking where it ends; use the image events if one is ever blamed wrongly.
        static string Owner(IReadOnlyList<KeyValuePair<ulong, string>> drivers, ulong routine)
        {
            int low = 0, high = drivers.Count - 1, at = -1;
            while (low <= high) { var mid = (low + high) / 2; if (drivers[mid].Key <= routine) { at = mid; low = mid + 1; } else high = mid - 1; }
            return at < 0 ? "" : drivers[at].Value;
        }

        static readonly KeyValuePair<string, Regex>[] Kinds = new Dictionary<string, string>
        {
            { "gpu", "nvlddmkm|amdkmdag|amdkmdap|igdkmd.*|dxgkrnl|dxgmms.*" },
            { "network", "ndis|tcpip|netio|afd|rt\\d+.*|e[12][a-z0-9]*|net(wtw|wbw|adapter).*|rtw.*|mtkw.*|qcwlan.*|athw.*|bcm.*" },
            { "audio", "hdaudbus|hdaudio|portcls|ks|rtkvhd.*|rthd.*|nvhda.*|usbaudio.*|intcaudio.*|atihd.*|amdhda.*" },
            { "usb", "usb.*|ucx01000|hid.*|mouclass|mouhid|kbdclass|kbdhid|iusb.*|amdxhc.*|xusb.*" },
            { "disk", "storport|stornvme|storahci|iastor.*|iavmd|rcraid.*|partmgr|volmgr|disk|classpnp|ntfs|fltmgr" },
            { "system", "ntoskrnl|hal|wdf01000|acpi|intelppm|amdppm|pci|msisadrv|clfs|win32k.*" },
        }.Select(k => new KeyValuePair<string, Regex>(k.Key, new Regex("^(" + k.Value + ")\\.(sys|exe|dll)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))).ToArray();

        /// <summary>gpu, network, audio, usb, disk, system or other: which advice fits.</summary>
        public static string KindOf(string file) => Kinds.FirstOrDefault(k => k.Value.IsMatch(file)).Key ?? "other";

        /// <summary>Kernel paths ("\SystemRoot\…", "\??\C:\…") as a path that opens.</summary>
        public static string ToPath(string kernelPath, string windows)
        {
            if (kernelPath.StartsWith(@"\SystemRoot\", StringComparison.OrdinalIgnoreCase)) return Path.Combine(windows, kernelPath.Substring(12));
            if (kernelPath.StartsWith(@"\??\", StringComparison.Ordinal)) return kernelPath.Substring(4);
            if (kernelPath.StartsWith(@"\Windows\", StringComparison.OrdinalIgnoreCase)) return Path.Combine(windows, kernelPath.Substring(9));
            return kernelPath;
        }

        static KeyValuePair<string, string> FromFile(string kernelPath)
        {
            try
            {
                var v = FileVersionInfo.GetVersionInfo(ToPath(kernelPath, Environment.GetFolderPath(Environment.SpecialFolder.Windows)));
                return new KeyValuePair<string, string>(v.FileDescription?.Trim(), v.CompanyName?.Trim());
            }
            catch (Exception) { return default(KeyValuePair<string, string>); } // the name is enough
        }
    }
}
