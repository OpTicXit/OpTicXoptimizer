using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Text.RegularExpressions;
using OpTicX.Engine.Changes;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Hardware
{
    /// <summary>How far Intel Application Optimization is set up on this PC. Intel offers no switch from outside its app: this only reads.</summary>
    public class ApoState
    {
        /// <summary>Intel's advanced mode asks for DTT "11405 or newer", counted from the 9.0 family.</summary>
        public static readonly Version NeededDtt = new Version(9, 0, 11405);

        public bool Dtt { get; set; }           // the Dynamic Tuning driver is installed
        public Version DttVersion { get; set; } // null = Windows does not say
        public bool Framework { get; set; }     // Intel's platform framework, the device the BIOS option brings
        public string AppId { get; set; }       // the Start menu entry of Intel's app; null = not found
        public int FastCores { get; set; }      // 0 = unknown
        public bool DttReady => Dtt && DttVersion != null && DttVersion >= NeededDtt;
        public bool DttOld => Dtt && DttVersion != null && DttVersion < NeededDtt;
    }

    public interface IApoSource { ApoState Read(); }

    public class WindowsApoSource : IApoSource
    {
        readonly ICommandRunner run;
        public WindowsApoSource(ICommandRunner run) { this.run = run; }

        public ApoState Read()
        {
            var s = new ApoState();
            foreach (var d in Drivers())
            {
                if (d.Key.IndexOf("Dynamic Tuning", StringComparison.OrdinalIgnoreCase) < 0) { s.Framework = true; continue; }
                s.Dtt = true;
                if (Version.TryParse(d.Value, out var v) && (s.DttVersion == null || v > s.DttVersion)) s.DttVersion = v;
            }
            try { s.FastCores = Fast(CpuTopology.Read()); } catch (Exception) { }
            try { s.AppId = FindApp(PowerShellCache.Run(run, "Get-StartApps | ForEach-Object { $_.Name + '|' + $_.AppID }").Output); } catch (Exception) { }
            return s;
        }

        public static int Fast(IReadOnlyList<CpuCore> cores) => cores.Count == 0 ? 0 : cores.Count(c => c.Efficiency == cores.Max(x => x.Efficiency));

        /// <summary>«Name|id» lines. Only an id made of plain characters is taken: it ends up on a command line.</summary>
        public static string FindApp(string lines) => (lines ?? "").Split('\n').Select(l => l.Trim().Split(new[] { '|' }, 2))
            .Where(p => p.Length == 2 && Regex.IsMatch(p[0], @"^Intel.*Application Optimization", RegexOptions.IgnoreCase) && Regex.IsMatch(p[1], @"^[A-Za-z0-9._!{}\\ ()-]+$"))
            .Select(p => p[1]).FirstOrDefault();

        static List<KeyValuePair<string, string>> Drivers()
        {
            var l = new List<KeyValuePair<string, string>>();
            try
            {
                using (var q = new ManagementObjectSearcher("SELECT DeviceName, DriverVersion FROM Win32_PnPSignedDriver WHERE DeviceName LIKE '%Dynamic Tuning%' OR DeviceName LIKE '%Innovation Platform Framework%'"))
                using (var found = q.Get())
                    foreach (ManagementBaseObject o in found) using (o) l.Add(new KeyValuePair<string, string>(o["DeviceName"] as string ?? "", o["DriverVersion"] as string));
            }
            catch (Exception) { }
            return l;
        }
    }
}
