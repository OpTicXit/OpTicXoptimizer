using System;
using System.Text.RegularExpressions;

namespace OpTicX.Engine.Overclock
{
    public enum CpuVerdict { Unlocked, Locked, Unknown }

    public static class CpuAnalysis
    {
        public static CpuVerdict Analyze(CpuInfo cpu, bool isLaptop, OverclockContent c)
        {
            if (cpu == null) return CpuVerdict.Unknown;
            if (isLaptop || cpu.Name == null) return CpuVerdict.Locked;
            if (c.UnlockedCpuPatterns.Count == 0) return CpuVerdict.Unknown; // empty or broken content: no verdict
            foreach (var p in c.UnlockedCpuPatterns)
                try { if (Regex.IsMatch(cpu.Name, p, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) return CpuVerdict.Unlocked; }
                catch (ArgumentException) { } // bad pattern: ignored
            return CpuVerdict.Locked;
        }

        public static string Platform(CpuInfo cpu)
        {
            var s = ((cpu?.Manufacturer ?? "") + " " + (cpu?.Name ?? "")).ToLowerInvariant();
            if (s.Contains("intel")) return "intel";
            if (s.Contains("amd")) return "amd";
            return null;
        }
    }
}
