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
        /// <summary>OverMs: time spent beyond the warning limit, all calls together.</summary>
        public double WorstMs, TotalMs, OverMs;
        public string Kind => DriverLatency.KindOf(File);
    }

    public class DriverReport
    {
        public DateTime At;
        public bool Lost;
        /// <summary>The PC slept or stalled in the middle: the times are not to be trusted.</summary>
        public bool Interrupted;
        /// <summary>Records left out because their times are impossible.</summary>
        public int Discarded;
        public double Seconds = DriverLatency.RunSeconds;
        public IReadOnlyList<DriverTime> Drivers = new DriverTime[0]; // slowest first
        /// <summary>The one to look at: a driver that is late again and again counts more than a single spike of another.</summary>
        public DriverTime Culprit => Drivers.Where(d => d.Long >= DriverLatency.Few).OrderByDescending(d => d.OverMs).FirstOrDefault() ?? Drivers.FirstOrDefault();
    }

    /// <summary>Finds the driver that holds a processor for too long: the usual cause of stutter and crackling sound that no setting fixes.</summary>
    public class DriverLatency
    {
        public const int RunSeconds = 60;
        /// <summary>Fewer slow calls than this may be chance.</summary>
        public const int Few = 3;
        // Microsoft asks drivers to stay under 0.1 ms. These are our own, looser limits: where it starts to be worth looking at, and where it can be heard or felt.
        public const double WarnMs = 0.5, BadMs = 1;

        public IRoutineTrace Trace;
        public Action<int> Wait; // ms
        public Func<double> Clock = () => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency; // seconds
        public Func<string, KeyValuePair<string, string>> Describe; // file -> description, company

        public static DriverLatency FromWindows() => new DriverLatency { Trace = new RoutineTrace(), Wait = Thread.Sleep, Describe = FromFile };

        class Stats { public int Count, Long; public double Total, Worst, Over; }

        public DriverReport Measure()
        {
            var before = Trace.Drivers();
            if (before.Count == 0) return new DriverReport { At = DateTime.Now };
            // Added up as they come: there can be tens of thousands a second.
            var byRoutine = new Dictionary<ulong, Stats>();
            int lost, odd = 0;
            var start = Clock();
            Trace.Start((routine, us) =>
            {
                lock (byRoutine)
                {
                    if (!(us >= 0 && us <= RunSeconds * 1e6)) { odd++; return; } // longer than the measurement itself, or not a number
                    if (!byRoutine.TryGetValue(routine, out var s)) byRoutine[routine] = s = new Stats();
                    var ms = us / 1000;
                    s.Count++; s.Total += ms;
                    if (ms > s.Worst) s.Worst = ms;
                    if (ms > WarnMs) { s.Long++; s.Over += ms - WarnMs; }
                }
            });
            try { Wait(RunSeconds * 1000); }
            finally { lost = Trace.Stop(); }
            var seconds = Clock() - start;
            // Read again: a device plugged in meanwhile brings its driver.
            var drivers = Trace.Drivers().Concat(before).GroupBy(d => d.Start).Select(g => g.First()).OrderBy(d => d.Start).ToList();
            var report = new DriverReport { At = DateTime.Now, Lost = lost > 0, Seconds = Math.Max(RunSeconds, seconds), Interrupted = seconds > RunSeconds + 15 };
            lock (byRoutine)
            {
                report.Discarded = Trace.Discarded + odd;
                report.Drivers = byRoutine.GroupBy(r => Owner(drivers, r.Key)).Select(g =>
                {
                    var about = g.Key == "" ? default(KeyValuePair<string, string>) : Describe(g.Key);
                    return new DriverTime
                    {
                        File = g.Key == "" ? "" : Path.GetFileName(g.Key), Description = about.Key ?? "", Company = about.Value ?? "",
                        Count = g.Sum(r => r.Value.Count), Long = g.Sum(r => r.Value.Long), TotalMs = g.Sum(r => r.Value.Total), OverMs = g.Sum(r => r.Value.Over), WorstMs = g.Max(r => r.Value.Worst),
                    };
                }).OrderByDescending(d => d.WorstMs).ToList();
            }
            return report;
        }

        // "" when the address belongs to none: blaming the nearest one would be a guess.
        static string Owner(IReadOnlyList<LoadedDriver> drivers, ulong routine)
        {
            int low = 0, high = drivers.Count - 1, at = -1;
            while (low <= high) { var mid = (low + high) / 2; if (drivers[mid].Start <= routine) { at = mid; low = mid + 1; } else high = mid - 1; }
            return at < 0 || drivers[at].Size != 0 && routine - drivers[at].Start >= drivers[at].Size ? "" : drivers[at].File;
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
