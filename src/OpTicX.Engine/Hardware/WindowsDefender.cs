using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Management;
using OpTicX.Engine.Changes;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Hardware
{
    /// <summary>Reads Microsoft Defender's live state over WMI and changes its scan preferences with Set-MpPreference.
    /// Read-only where it can be; every write is a documented, reversible preference, never a way to switch Defender off.</summary>
    public class WindowsDefender : IDefender
    {
        const string DefenderNs = @"root\Microsoft\Windows\Defender";
        const string SecurityNs = @"root\SecurityCenter2";
        readonly ICommandRunner _runner;

        public WindowsDefender(ICommandRunner runner) { _runner = runner; }

        public bool Available
        {
            get { try { return Row(DefenderNs, "SELECT AntivirusEnabled FROM MSFT_MpComputerStatus", _ => true) == true; } catch { return false; } }
        }

        public DefenderReadings ReadStatus()
        {
            var r = new DefenderReadings();
            try
            {
                var got = Row(DefenderNs, "SELECT AntivirusEnabled, RealTimeProtectionEnabled, AntispywareEnabled, BehaviorMonitorEnabled, IsTamperProtected, AMRunningMode FROM MSFT_MpComputerStatus", o =>
                {
                    r.AntivirusEnabled = Bool(o, "AntivirusEnabled");
                    r.RealTimeProtectionEnabled = Bool(o, "RealTimeProtectionEnabled");
                    r.AntispywareEnabled = Bool(o, "AntispywareEnabled");
                    r.BehaviorMonitorEnabled = Bool(o, "BehaviorMonitorEnabled");
                    r.IsTamperProtected = Bool(o, "IsTamperProtected");
                    r.RunningMode = o["AMRunningMode"] as string;
                    return true;
                });
                r.WmiAvailable = got == true;
            }
            catch { r.WmiAvailable = false; }
            r.Others = OtherAntiviruses();
            return r;
        }

        public DefenderPrefs ReadPrefs()
        {
            var p = new DefenderPrefs();
            Row(DefenderNs, "SELECT * FROM MSFT_MpPreference", o =>
            {
                p.ScanAvgCpuLoadFactor = Int(o, "ScanAvgCPULoadFactor");
                p.ScanOnlyIfIdleEnabled = Bool(o, "ScanOnlyIfIdleEnabled");
                p.DisableCpuThrottleOnIdleScans = Bool(o, "DisableCpuThrottleOnIdleScans");
                p.RandomizeScheduleTaskTimes = Bool(o, "RandomizeScheduleTaskTimes");
                p.DisableCatchupQuickScan = Bool(o, "DisableCatchupQuickScan");
                p.DisableCatchupFullScan = Bool(o, "DisableCatchupFullScan");
                p.ExclusionPaths = (Get(o, "ExclusionPath") as string[])?.ToList() ?? new List<string>();
                return true;
            });
            return p;
        }

        public DefenderActivity ReadActivity()
        {
            var a = new DefenderActivity();
            try
            {
                var procs = Process.GetProcessesByName("MsMpEng");
                try
                {
                    var p = procs.FirstOrDefault();
                    if (p != null)
                    {
                        a.Running = true;
                        a.WorkingSetBytes = p.WorkingSet64;
                        try { a.CpuSeconds = p.TotalProcessorTime.TotalSeconds; } catch { }
                        // The engine idles near 150-250 MB; well above that means a scan or heavy real-time work is in progress.
                        a.HighActivity = a.WorkingSetBytes > 400L * 1024 * 1024;
                    }
                }
                finally { foreach (var p in procs) p.Dispose(); }
            }
            catch { }
            return a;
        }

        public void ApplyPrefs(DefenderPrefs t)
        {
            if (t == null) return;
            var args = new List<string>();
            if (t.ScanAvgCpuLoadFactor.HasValue) args.Add("-ScanAvgCPULoadFactor " + Clamp(t.ScanAvgCpuLoadFactor.Value, 0, 100));
            if (t.ScanOnlyIfIdleEnabled.HasValue) args.Add("-ScanOnlyIfIdleEnabled " + Ps(t.ScanOnlyIfIdleEnabled.Value));
            if (t.DisableCpuThrottleOnIdleScans.HasValue) args.Add("-DisableCpuThrottleOnIdleScans " + Ps(t.DisableCpuThrottleOnIdleScans.Value));
            if (t.RandomizeScheduleTaskTimes.HasValue) args.Add("-RandomizeScheduleTaskTimes " + Ps(t.RandomizeScheduleTaskTimes.Value));
            if (t.DisableCatchupQuickScan.HasValue) args.Add("-DisableCatchupQuickScan " + Ps(t.DisableCatchupQuickScan.Value));
            if (t.DisableCatchupFullScan.HasValue) args.Add("-DisableCatchupFullScan " + Ps(t.DisableCatchupFullScan.Value));
            if (args.Count == 0) return;
            Run("Set-MpPreference " + string.Join(" ", args));
        }

        public void AddExclusion(string path) { Run("Add-MpPreference -ExclusionPath " + Quote(path)); }
        public void RemoveExclusion(string path) { Run("Remove-MpPreference -ExclusionPath " + Quote(path)); }

        void Run(string script)
        {
            try
            {
                var r = PowerShellCache.Run(_runner, script);
                if (r.ExitCode != 0) throw new InvalidOperationException("PowerShell failed (" + r.ExitCode + "): " + (r.Output ?? "").Trim());
            }
            finally { PowerShellCache.Clear(_runner); }
        }

        IReadOnlyList<OtherAntivirus> OtherAntiviruses()
        {
            var list = new List<OtherAntivirus>();
            try
            {
                using (var s = new ManagementObjectSearcher(new ManagementScope(SecurityNs), new ObjectQuery("SELECT displayName, productState FROM AntiVirusProduct"), new EnumerationOptions { Timeout = TimeSpan.FromSeconds(10), ReturnImmediately = true }))
                using (var all = s.Get())
                    foreach (ManagementBaseObject o in all) using (o)
                    {
                        var name = o["displayName"] as string;
                        if (string.IsNullOrWhiteSpace(name) || name.IndexOf("Windows Defender", StringComparison.OrdinalIgnoreCase) >= 0
                            || name.IndexOf("Microsoft Defender", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                        var state = Convert.ToInt32(o["productState"] ?? 0, CultureInfo.InvariantCulture);
                        list.Add(new OtherAntivirus { Name = name.Trim(), Enabled = AvEnabled(state), UpToDate = (state & 0xFF) == 0 });
                    }
            }
            catch { }
            return list;
        }

        // SecurityCenter2 productState: the middle byte near 0x10/0x11 means real-time protection is on. Heuristic, so the
        // Passive running mode Defender itself reports is what the page trusts first; this only names the other product.
        static bool AvEnabled(int state) { var mid = (state & 0xFF00) >> 8; return mid == 0x10 || mid == 0x11; }

        static bool? Row(string ns, string query, Func<ManagementBaseObject, bool> read)
        {
            var r = PowerShellCache.Row(ns, query, o => (object)read(o));
            return r == null ? (bool?)null : (bool)r;
        }

        // Older Windows versions lack some of these settings: missing reads as null instead of failing the whole read.
        static object Get(ManagementBaseObject o, string name) { try { return o[name]; } catch (ManagementException) { return null; } }
        static bool? Bool(ManagementBaseObject o, string name) { var v = Get(o, name); return v == null ? (bool?)null : Convert.ToBoolean(v, CultureInfo.InvariantCulture); }
        static int? Int(ManagementBaseObject o, string name) { var v = Get(o, name); return v == null ? (int?)null : Convert.ToInt32(v, CultureInfo.InvariantCulture); }
        static string Ps(bool b) => b ? "$true" : "$false";
        static int Clamp(int v, int lo, int hi) => Math.Max(lo, Math.Min(hi, v));
        static string Quote(string path) { if (path != null && path.IndexOf('\'') >= 0) throw new ArgumentException("bad path"); return "'" + path + "'"; }
    }
}
