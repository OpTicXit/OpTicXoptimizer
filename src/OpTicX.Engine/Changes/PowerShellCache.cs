using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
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
        public static CommandResult Listing(ICommandRunner runner, string script)
        {
            var d = Cache.GetOrCreateValue(runner);
            var r = d.GetOrAdd(script, s => new Lazy<CommandResult>(() => Run(runner, s)));
            try { return r.Value; }
            catch { d.TryRemove(script, out _); throw; }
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
