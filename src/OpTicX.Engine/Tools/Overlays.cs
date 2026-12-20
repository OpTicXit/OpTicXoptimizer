using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace OpTicX.Engine.Tools
{
    public class OverlayApp { public string Id; public string Name; }

    /// Programs that draw over games and are open now. Read-only: it sees the process, not whether its overlay
    /// setting is on, and never opens another program's files.
    public static class Overlays
    {
        static readonly (string Id, string Name, string[] Processes)[] Known =
        {
            ("discord", "Discord", new[] { "Discord" }),
            ("steam", "Steam", new[] { "steam" }),
            ("nvidia", "NVIDIA", new[] { "NVIDIA Overlay", "NVIDIA Share" }),
            ("rtss", "RivaTuner Statistics Server", new[] { "RTSS" }),
            ("gamebar", "Xbox Game Bar", new[] { "GameBar" }),
            ("overwolf", "Overwolf", new[] { "Overwolf" }),
            ("medal", "Medal", new[] { "Medal" }),
            ("ubisoft", "Ubisoft Connect", new[] { "UbisoftConnect", "upc" }),
        };

        public static IReadOnlyList<OverlayApp> Running(IEnumerable<string> processNames)
        {
            var open = new HashSet<string>(processNames ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            return Known.Where(k => k.Processes.Any(open.Contains)).Select(k => new OverlayApp { Id = k.Id, Name = k.Name }).ToList();
        }

        public static IEnumerable<string> ProcessNames()
        {
            var names = new List<string>();
            foreach (var p in Process.GetProcesses())
                using (p) try { names.Add(p.ProcessName); } catch (InvalidOperationException) { }
            return names;
        }
    }
}
