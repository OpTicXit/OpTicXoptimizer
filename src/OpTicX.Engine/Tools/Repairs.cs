using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;
using OpTicX.Engine.Engine;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Tools
{
    public class RepairStep
    {
        public string Text;        // what it does, for the log
        public Func<string> Run;   // null = ok, else the reason
        public bool Optional;      // a failure here does not fail the repair
    }

    public class Repair
    {
        public string Id;
        public bool NeedsRestart, Slow;
        public List<RepairStep> Steps = new List<RepairStep>();
    }

    public class RepairResult { public bool Ok; public List<string> Errors = new List<string>(); }

    /// <summary>The Repairs page: each one puts Windows' own settings back. Nothing here deletes user files or saved Wi-Fi networks.</summary>
    public static class Repairs
    {
        // slow: a runner with a long timeout, for DISM, SFC and the disk.
        public static IReadOnlyList<Repair> All(ICommandRunner run, ICommandRunner slow, IRegistry reg, Func<string> revertCoreIsolation = null, Func<string> revertDefender = null)
        {
            RepairStep Cmd(ICommandRunner r, string exe, string args, bool optional, params int[] ok) => new RepairStep
            {
                Text = exe + " " + args, Optional = optional,
                Run = () => { var x = r.Run(exe, args); return x.ExitCode == 0 || ok.Contains(x.ExitCode) ? null : exe + ": " + x.ExitCode; },
            };
            RepairStep Do(string exe, string args, params int[] ok) => Cmd(run, exe, args, false, ok);
            RepairStep Maybe(string exe, string args) => Cmd(run, exe, args, true);
            RepairStep Start(string service, string start) => Maybe("sc.exe", "config " + service + " start= " + start);
            RepairStep Ps(string script, bool optional) => Cmd(run, "powershell.exe", "-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"" + script + "\"", optional);
            RepairStep Delete(string path, string name) => new RepairStep { Text = "delete " + path + "\\" + name, Optional = true, Run = () => { reg.DeleteValue(path, name); return null; } };

            const string WuPolicy = @"HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate";
            const string WuPause = @"HKLM\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings";
            const string DefPolicy = @"HKLM\SOFTWARE\Policies\Microsoft\Windows Defender";
            var win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            var drive = (Path.GetPathRoot(win) ?? "C:\\").Substring(0, 1);

            return new[]
            {
                new Repair { Id = "network", NeedsRestart = true, Steps = { Start("WlanSvc", "auto"), Start("Dhcp", "auto"), Do("netsh.exe", "winsock reset"), Do("netsh.exe", "int ip reset", 1), Do("ipconfig.exe", "/flushdns") } },
                new Repair { Id = "bluetooth", NeedsRestart = true, Steps = { Start("bthserv", "demand"), Start("BTAGService", "demand"), Start("BthAvctpSvc", "demand"), Start("DeviceAssociationService", "demand"),
                    Cmd(run, "net.exe", "start bthserv", true, 2), Do("pnputil.exe", "/scan-devices") } },
                new Repair { Id = "store", Steps = { Start("InstallService", "demand"), Start("ClipSVC", "demand"), Start("LicenseManager", "demand"), Start("wuauserv", "demand"), Start("BITS", "demand"), Do("wsreset.exe", "") } },
                new Repair { Id = "windows-update", NeedsRestart = true, Steps = { Delete(WuPolicy, "DoNotConnectToWindowsUpdateInternetLocations"), Delete(WuPolicy, "WUServer"), Delete(WuPolicy, "WUStatusServer"),
                    Delete(WuPolicy + "\\AU", "NoAutoUpdate"), Delete(WuPolicy + "\\AU", "UseWUServer"),
                    Delete(WuPause, "PauseUpdatesExpiryTime"), Delete(WuPause, "PauseFeatureUpdatesEndTime"), Delete(WuPause, "PauseQualityUpdatesEndTime"),
                    Start("wuauserv", "demand"), Start("UsoSvc", "delayed-auto"), Start("BITS", "demand"), Start("CryptSvc", "auto"),
                    Cmd(run, "net.exe", "stop wuauserv", true, 2), Cmd(run, "net.exe", "stop bits", true, 2),
                    new RepairStep { Text = "SoftwareDistribution\\Download", Optional = true, Run = () => { new TempCleaner(new[] { Path.Combine(win, @"SoftwareDistribution\Download") }, TimeSpan.Zero).Clean(); return null; } },
                    Do("UsoClient.exe", "StartScan") } },
                new Repair { Id = "defender", NeedsRestart = true, Steps = { new RepairStep { Text = "services", Run = revertDefender ?? (() => null) }, Delete(DefPolicy, "DisableAntiSpyware"), Delete(DefPolicy, "DisableAntiVirus"), Delete(DefPolicy + @"\Real-Time Protection", "DisableRealtimeMonitoring"),
                    Delete(DefPolicy + @"\Real-Time Protection", "DisableBehaviorMonitoring"), Delete(DefPolicy + @"\Real-Time Protection", "DisableOnAccessProtection"), Delete(DefPolicy + @"\Real-Time Protection", "DisableScanOnRealtimeEnable"),
                    Ps("Set-MpPreference -DisableRealtimeMonitoring $false -ErrorAction Stop", false), Ps("Update-MpSignature -ErrorAction Stop", true) } },
                // Errors 2502 and 2503: installers cannot write in Windows\Temp. Same permissions Windows ships, by SID so they work in any language.
                new Repair { Id = "installer", Steps = { Do("icacls.exe", "\"" + Path.Combine(win, "Temp") + "\" /grant *S-1-5-32-545:(CI)(S,WD,AD,X) *S-1-5-32-544:(OI)(CI)F *S-1-5-18:(OI)(CI)F *S-1-3-0:(OI)(CI)(IO)F"),
                    Start("msiserver", "demand"), Do("msiexec.exe", "/unregister"), Do("msiexec.exe", "/regserver") } },
                // deletevalue fails when the value is not there, which is how Windows ships: nothing to undo.
                new Repair { Id = "timers", NeedsRestart = true, Steps = { Cmd(run, "bcdedit.exe", "/deletevalue {current} disabledynamictick", true), Cmd(run, "bcdedit.exe", "/deletevalue {current} useplatformclock", true), Cmd(run, "bcdedit.exe", "/deletevalue {current} useplatformtick", true),
                    new RepairStep { Text = "check", Run = () => {
                        var x = run.Run("bcdedit.exe", "/enum {current}");
                        if (x.ExitCode != 0) return "bcdedit.exe: " + x.ExitCode;
                        var left = new[] { "disabledynamictick", "useplatformclock", "useplatformtick" }.Where(v => (x.Output ?? "").IndexOf(v, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
                        return left.Count == 0 ? null : string.Join(", ", left); } } } },
                new Repair { Id = "tcp", Steps = { Do("netsh.exe", "int tcp set global autotuninglevel=normal"), Do("netsh.exe", "int tcp set global ecncapability=default"), Do("netsh.exe", "int tcp set global timestamps=default"), Do("netsh.exe", "int tcp set global rsc=default") } },
                new Repair { Id = "power", Steps = { Start("Power", "auto"), Do("powercfg.exe", "/restoredefaultschemes") } },
                // What Vanguard asks for: CFG, DEP and the hypervisor start on. Memory integrity only goes back if OpTicX turned it off.
                new Repair { Id = "valorant", NeedsRestart = true, Steps = { Ps("Set-ProcessMitigation -System -Enable CFG -ErrorAction Stop", false), Do("bcdedit.exe", "/set {current} nx OptIn"), Do("bcdedit.exe", "/set {current} hypervisorlaunchtype auto"),
                    new RepairStep { Text = "core isolation", Run = revertCoreIsolation ?? (() => null) } } },
                // 3010: done, restart needed.
                new Repair { Id = "system-files", Slow = true, Steps = { Cmd(slow, "dism.exe", "/Online /Cleanup-Image /RestoreHealth", true, 3010), Cmd(slow, "sfc.exe", "/scannow", false) } },
                new Repair { Id = "disk-check", Slow = true, Steps = { Cmd(slow, "chkdsk.exe", drive + ":", false) } },
                new Repair { Id = "disk-repair", Slow = true, NeedsRestart = true, Steps = { Cmd(slow, "powershell.exe", "-NoProfile -NonInteractive -Command \"Repair-Volume -DriveLetter " + drive + " -SpotFix -ErrorAction Stop\"", false) } },
            };
        }

        /// <summary>Runs every step; a failed one is reported and the rest still run. Never throws.</summary>
        public static RepairResult Run(Repair repair, Action<string> log, Action<int, int> progress = null)
        {
            var res = new RepairResult();
            for (var i = 0; i < repair.Steps.Count; i++)
            {
                var s = repair.Steps[i];
                progress?.Invoke(i + 1, repair.Steps.Count);
                string err;
                try { err = s.Run(); } catch (Exception e) { err = e.Message; }
                log?.Invoke((err == null ? "repair | " : "error | repair | ") + repair.Id + " | " + s.Text + (err == null ? " | ok" : " | " + err));
                if (err != null && !s.Optional) res.Errors.Add(err);
            }
            res.Ok = res.Errors.Count == 0;
            return res;
        }
    }
}
