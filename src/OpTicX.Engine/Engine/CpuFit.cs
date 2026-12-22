using System;
using System.Text.RegularExpressions;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Engine
{
    public enum CpuFit { Unknown, No, Limited, Yes }

    /// <summary>Whether what an entry explains is for this PC's processor.</summary>
    public static class CpuFits
    {
        public static CpuFit Of(CpuSpec spec, SystemInfo s)
        {
            if (spec == null || string.IsNullOrWhiteSpace(s?.CpuName)) return CpuFit.Unknown;
            if (spec.Hybrid) return s.HybridCpu ? CpuFit.Yes : CpuFit.No;
            return Is(spec.Fits, s.CpuName) ? CpuFit.Yes : Is(spec.Limited, s.CpuName) ? CpuFit.Limited : CpuFit.No;
        }

        static bool Is(string pattern, string name) => !string.IsNullOrEmpty(pattern) && Regex.IsMatch(name, pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>«12th Gen Intel(R) Core(TM) i5-12450H» reads as «Intel Core i5-12450H».</summary>
        public static string Short(string name) =>
            Regex.Replace(Regex.Replace(name ?? "", @"\((R|TM)\)|^\d+th Gen |\bCPU\b.*$|\s\d+-Core Processor.*$", "", RegexOptions.IgnoreCase), @"\s+", " ").Trim();
    }
}
