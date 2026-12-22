using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace OpTicX.Engine.Tools
{
    public class ProcessGroup { public string Name; public int Count; public long MemoryBytes; }

    public interface IProcessList
    {
        // Apps grouped by name, the ones using the most memory first.
        IReadOnlyList<ProcessGroup> Top(int count);
        // Ends every process with that name. Returns null on success, else the reason.
        string End(string name);
    }

    public class WindowsProcessList : IProcessList
    {
        // Ending these breaks or restarts Windows; the list never offers them.
        static readonly HashSet<string> Protected = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "System", "Idle", "Registry", "smss", "csrss", "wininit", "winlogon", "services", "lsass", "lsaiso", "svchost",
            "dwm", "explorer", "fontdrvhost", "sihost", "ctfmon", "MsMpEng", "NisSrv", "SecurityHealthService", "spoolsv",
            "Memory Compression", "audiodg", "conhost", "RuntimeBroker", "StartMenuExperienceHost", "ShellExperienceHost",
            "TextInputHost", "SearchHost", "taskhostw", "WUDFHost", "dllhost", "LsaIso", "OpTicXoptimizer", "OpTicX.Cli",
        };

        public static bool IsProtected(string name) => Protected.Contains(name ?? "");

        // Its own memory only: the working set counts what several copies share once for each of them.
        public IReadOnlyList<ProcessGroup> Top(int count)
        {
            var all = Process.GetProcesses();
            try
            {
                return all.GroupBy(p => p.ProcessName, StringComparer.OrdinalIgnoreCase)
                    .Where(g => !IsProtected(g.Key))
                    .Select(g => new ProcessGroup { Name = g.Key, Count = g.Count(), MemoryBytes = g.Sum(p => { try { return p.PrivateMemorySize64; } catch { return 0L; } }) })
                    .OrderByDescending(g => g.MemoryBytes).Take(count).ToList();
            }
            finally { foreach (var p in all) p.Dispose(); }
        }

        public string End(string name)
        {
            if (IsProtected(name)) return "protected";
            string err = null;
            foreach (var p in Process.GetProcessesByName(name))
                using (p)
                    try { if (p.Id != Process.GetCurrentProcess().Id) p.Kill(); }
                    catch (Exception e) { err = e.Message; }
            return err;
        }
    }
}
