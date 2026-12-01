using System.Collections.Generic;
using System.Runtime.CompilerServices;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Changes
{
    // One PowerShell listing per runner and script, shared by every appx and Defender change, so N Detects
    // spawn PowerShell once on a weak PC. Any Write through those changes, and the app's "Refresh", drop it.
    public static class PowerShellCache
    {
        static readonly ConditionalWeakTable<ICommandRunner, Dictionary<string, CommandResult>> Cache =
            new ConditionalWeakTable<ICommandRunner, Dictionary<string, CommandResult>>();

        public static CommandResult Run(ICommandRunner runner, string script) =>
            runner.Run("powershell.exe", "-NoProfile -NonInteractive -Command \"" + script + "\"");

        // Cached result of a read-only script, failures included.
        public static CommandResult Listing(ICommandRunner runner, string script)
        {
            var d = Cache.GetOrCreateValue(runner);
            lock (d)
            {
                if (!d.TryGetValue(script, out var r)) d[script] = r = Run(runner, script);
                return r;
            }
        }

        public static void Clear(ICommandRunner runner)
        {
            if (runner != null && Cache.TryGetValue(runner, out var d)) lock (d) d.Clear();
        }

        public static HashSet<string> Lines(string output)
        {
            var set = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
            foreach (var l in (output ?? "").Split('\r', '\n')) if (l.Trim().Length > 0) set.Add(l.Trim());
            return set;
        }
    }
}
