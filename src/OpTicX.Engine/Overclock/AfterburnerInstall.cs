using System;
using System.IO;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Overclock
{
    public static class AfterburnerInstall
    {
        const string ExeName = "MSIAfterburner.exe";
        static readonly string[] UninstallRoots =
        {
            @"HKLM\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall",
            @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
        };

        // Uninstall entry first, then the default folder; null when the file is not there.
        public static string FindExe(IRegistry reg, Func<string, bool> fileExists)
        {
            foreach (var root in UninstallRoots)
            {
                try
                {
                    foreach (var sub in reg.GetSubKeyNames(root))
                    {
                        var key = root + "\\" + sub;
                        var name = reg.GetValue(key, "DisplayName") as string;
                        if (name == null || !name.StartsWith("MSI Afterburner", StringComparison.OrdinalIgnoreCase)) continue;
                        var loc = (reg.GetValue(key, "InstallLocation") as string ?? "").Trim().Trim('"');
                        if (loc.Length == 0) continue;
                        var exe = Path.Combine(loc, ExeName);
                        if (fileExists(exe)) return exe;
                    }
                }
                catch (Exception) { /* unreadable hive: try the next one */ }
            }
            var pf = Environment.GetEnvironmentVariable("ProgramFiles(x86)");
            if (string.IsNullOrEmpty(pf)) return null;
            var def = Path.Combine(pf, "MSI Afterburner", ExeName);
            return fileExists(def) ? def : null;
        }

        // processRunning gets the process name without extension.
        public static bool IsRunning(Func<string, bool> processRunning) => processRunning("MSIAfterburner");
    }
}
