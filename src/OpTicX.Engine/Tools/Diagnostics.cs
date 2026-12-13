using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;

namespace OpTicX.Engine.Tools
{
    public class ErrorGroup { public string Kind; public int Count; public DateTime Last; } // gpu-reset | power-loss | hardware | disk | app-crash
    public class TimerSample { public double RequestedMs, RealMs, SleepMs; }
    public class DiskHealth { public string Name; public string Status; } // healthy | warning | unhealthy | unknown
    public class DriverProblem { public string Name; public int Code; }

    public interface IDiagnostics
    {
        IReadOnlyList<ErrorGroup> Errors(int days);
        IReadOnlyList<TimerSample> TimerTest();
        IReadOnlyList<DiskHealth> Disks();
        IReadOnlyList<DriverProblem> Drivers();
    }

    /// <summary>The Diagnostics page. Reads only; the timer test lets go of the timer when it ends.</summary>
    public class WindowsDiagnostics : IDiagnostics
    {
        static readonly string[][] Queries =
        {
            new[] { "gpu-reset", "System", "Provider[@Name='Display'] and EventID=4101" },
            new[] { "power-loss", "System", "Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=41" },
            new[] { "hardware", "System", "Provider[@Name='Microsoft-Windows-WHEA-Logger'] and (Level=1 or Level=2 or Level=3)" },
            new[] { "disk", "System", "(Provider[@Name='disk'] and (EventID=7 or EventID=51 or EventID=153)) or (Provider[@Name='Ntfs' or @Name='Microsoft-Windows-Ntfs'] and EventID=55)" },
            new[] { "app-crash", "Application", "Provider[@Name='Application Error'] and EventID=1000" },
        };

        public IReadOnlyList<ErrorGroup> Errors(int days)
        {
            var since = DateTime.UtcNow.AddDays(-days).ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
            var list = new List<ErrorGroup>();
            foreach (var q in Queries)
                try
                {
                    var g = new ErrorGroup { Kind = q[0] };
                    using (var r = new EventLogReader(new EventLogQuery(q[1], PathType.LogName, "*[System[(" + q[2] + ") and TimeCreated[@SystemTime>='" + since + "']]]") { ReverseDirection = true }))
                        for (EventRecord e; g.Count < 1000 && (e = r.ReadEvent()) != null;)
                            using (e) { if (g.Count++ == 0) g.Last = e.TimeCreated ?? DateTime.Now; }
                    if (g.Count > 0) list.Add(g);
                }
                catch (Exception) { } // a log that cannot be read is left out
            return list;
        }

        [DllImport("ntdll.dll")] static extern int NtSetTimerResolution(uint desired, bool set, out uint current);
        [DllImport("ntdll.dll")] static extern int NtQueryTimerResolution(out uint coarsest, out uint finest, out uint current);

        // How long Sleep(1) really takes with each timer setting: the number games feel.
        public IReadOnlyList<TimerSample> TimerTest()
        {
            var list = new List<TimerSample>();
            NtQueryTimerResolution(out var coarsest, out var finest, out _);
            foreach (var want in new[] { coarsest, 10000u, 6000u, 5070u, finest }.Where(w => w >= finest).Distinct())
            {
                var set = want < coarsest;
                if (set) NtSetTimerResolution(want, true, out _);
                try
                {
                    Thread.Sleep(20);
                    NtQueryTimerResolution(out _, out _, out var real);
                    var times = new List<double>();
                    for (var i = 0; i < 60; i++) { var w = Stopwatch.StartNew(); Thread.Sleep(1); times.Add(w.Elapsed.TotalMilliseconds); }
                    times.Sort();
                    list.Add(new TimerSample { RequestedMs = want / 10000.0, RealMs = real / 10000.0, SleepMs = Math.Round(times[times.Count / 2], 3) });
                }
                finally { if (set) NtSetTimerResolution(want, false, out _); }
            }
            return list;
        }

        public IReadOnlyList<DiskHealth> Disks() => Wmi(@"root\Microsoft\Windows\Storage", "SELECT FriendlyName, HealthStatus FROM MSFT_PhysicalDisk", o => new DiskHealth
        {
            Name = (o["FriendlyName"] as string)?.Trim(),
            Status = o["HealthStatus"] == null ? "unknown" : Convert.ToInt32(o["HealthStatus"]) == 0 ? "healthy" : Convert.ToInt32(o["HealthStatus"]) == 1 ? "warning" : Convert.ToInt32(o["HealthStatus"]) == 2 ? "unhealthy" : "unknown",
        });

        // 22 = turned off on purpose, 45 = not connected: neither is a problem.
        public IReadOnlyList<DriverProblem> Drivers() => Wmi(@"root\CIMV2", "SELECT Name, ConfigManagerErrorCode FROM Win32_PnPEntity WHERE ConfigManagerErrorCode <> 0",
            o => new DriverProblem { Name = o["Name"] as string ?? "?", Code = Convert.ToInt32(o["ConfigManagerErrorCode"]) }).Where(d => d.Code != 22 && d.Code != 45).ToList();

        static List<T> Wmi<T>(string scope, string query, Func<ManagementBaseObject, T> map)
        {
            var list = new List<T>();
            try
            {
                using (var s = new ManagementObjectSearcher(scope, query))
                using (var r = s.Get())
                    foreach (var o in r) using (o) list.Add(map(o));
            }
            catch (Exception) { }
            return list;
        }
    }

    /// <summary>Takes personal data out of anything the user may share: names, personal paths, addresses and serial-like ids.</summary>
    public static class Privacy
    {
        static readonly Regex Users = new Regex(@"(?i)([a-z]:[\\/]+users[\\/]+)[^\\/\r\n""'|<>]+", RegexOptions.CultureInvariant);
        static readonly Regex Mail = new Regex(@"[\w.+-]+@[\w-]+(\.[\w-]+)+");
        static readonly Regex Mac = new Regex(@"\b([0-9A-Fa-f]{2}[:-]){5}[0-9A-Fa-f]{2}\b");
        static readonly Regex Ip4 = new Regex(@"\b(?:(?:25[0-5]|2[0-4]\d|1?\d?\d)\.){3}(?:25[0-5]|2[0-4]\d|1?\d?\d)\b");
        static readonly Regex Ip6 = new Regex(@"(?i)(?<![\w:])(?=:*[0-9a-f])(?:[0-9a-f]{0,4}:){2,7}[0-9a-f]{0,4}(?![\w:])");
        static readonly Regex Sid = new Regex(@"S-1-5-21(-\d+)+");
        // The last part of a device path is the serial number of that very device.
        static readonly Regex Device = new Regex(@"(?i)\b((?:USB|USBSTOR|HID|PCI|SCSI|HDAUDIO|SWD|BTHENUM|DISPLAY)\\[^\\\s|]+)\\[^\s|:]+");

        public static string Clean(string text, string user = null, string machine = null)
        {
            if (string.IsNullOrEmpty(text)) return text ?? "";
            text = Users.Replace(text, "$1<usuario>");
            text = Device.Replace(Sid.Replace(Mail.Replace(Mac.Replace(text, "<mac>"), "<correo>"), "<sid>"), "$1\\<serie>");
            text = Ip6.Replace(Ip4.Replace(text, "<ip>"), m => Regex.IsMatch(m.Value, @"^\d{1,2}:\d{2}:\d{2}$") ? m.Value : "<ip>"); // a time is not an address
            foreach (var n in new[] { machine ?? Environment.MachineName, user ?? Environment.UserName })
                if (!string.IsNullOrWhiteSpace(n) && n.Length > 1) text = Regex.Replace(text, @"(?<!\w)" + Regex.Escape(n) + @"(?!\w)", "<usuario>", RegexOptions.IgnoreCase);
            return text;
        }
    }
}
