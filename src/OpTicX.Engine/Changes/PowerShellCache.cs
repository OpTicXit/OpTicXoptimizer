using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Management;
using System.Runtime.CompilerServices;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Changes
{
    // One PowerShell listing per runner and script, shared by every appx and Defender change, so N Detects
    // spawn PowerShell once on a weak PC. Any Write through those changes, and the app's "Refresh", drop it.
    public static class PowerShellCache
    {
        static readonly ConditionalWeakTable<ICommandRunner, ConcurrentDictionary<string, Lazy<CommandResult>>> Cache =
            new ConditionalWeakTable<ICommandRunner, ConcurrentDictionary<string, Lazy<CommandResult>>>();

        public static CommandResult Run(ICommandRunner runner, string script) =>
            runner.Run("powershell.exe", "-NoProfile -NonInteractive -Command \"" + script + "\"");

        // Cached result of a read-only script, failures included (not a timeout). Different scripts can run at the same time; the same one runs once.
        // direct: the same answer without starting PowerShell (half a second here, several on a slow PC); null or a failure = ask PowerShell.
        public static CommandResult Listing(ICommandRunner runner, string script, Func<string> direct = null)
        {
            var d = Cache.GetOrCreateValue(runner);
            var r = d.GetOrAdd(script, s => new Lazy<CommandResult>(() => Direct(runner, direct) ?? Run(runner, s)));
            try { return r.Value; }
            catch { d.TryRemove(script, out _); throw; }
        }

        static CommandResult Direct(ICommandRunner runner, Func<string> direct)
        {
            if (direct == null || !((runner as BatchRunner)?.Direct ?? false)) return null;
            try { var o = direct(); return o == null ? null : new CommandResult { ExitCode = 0, Output = o }; }
            catch (Exception) { return null; }
        }

        /// <summary>One row of a WMI class; null when there is none.</summary>
        internal static T Row<T>(string scope, string query, Func<ManagementBaseObject, T> read) where T : class
        {
            using (var s = new ManagementObjectSearcher(new ManagementScope(scope), new ObjectQuery(query), new EnumerationOptions { Timeout = TimeSpan.FromSeconds(10), ReturnImmediately = true }))
            using (var all = s.Get())
                foreach (ManagementBaseObject o in all) using (o) return read(o);
            return null;
        }

        public static void Clear(ICommandRunner runner)
        {
            if (runner != null && Cache.TryGetValue(runner, out var d)) d.Clear();
        }

        public static HashSet<string> Lines(string output)
        {
            var set = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            foreach (var l in (output ?? "").Split('\r', '\n')) if (l.Trim().Length > 0) set.Add(l.Trim());
            return set;
        }
    }
}
