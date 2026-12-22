using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using OpTicX.Engine.Overclock;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Hardware
{
    public class GpuCard
    {
        public string Name, Vendor, Driver; // Vendor: nvidia | amd | intel | null
        public bool Integrated;
        public long MemoryBytes;            // its own memory; small or zero on integrated graphics
    }

    /// <summary>The graphics cards in this PC. Integrated or not is what Direct3D says (does it share the RAM?), not a guess from the name.</summary>
    public static class GpuCards
    {
        const string Class = @"HKLM\SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";

        public static IReadOnlyList<GpuCard> Read(IRegistry reg)
        {
            var list = new List<GpuCard>(); var seen = new HashSet<long>();
            foreach (var a in ComputeLoad.Adapters())
                try
                {
                    // 0x1414: Windows' software renderer.
                    if (a.Desc.VendorId == 0x1414 || !seen.Add(a.Desc.Luid)) continue;
                    var name = a.Desc.Name.Trim();
                    list.Add(new GpuCard { Name = name, Vendor = VendorOf(a.Desc.VendorId), MemoryBytes = (long)a.Desc.Video.ToUInt64(), Integrated = ComputeLoad.SharesMemory(a.Pointer), Driver = DriverOf(reg, name) });
                }
                finally { Marshal.Release(a.Pointer); }
            return list.OrderBy(g => g.Integrated).ToList();
        }

        /// <summary>Only the makers, each once: asks for no device, so it takes milliseconds.</summary>
        public static IReadOnlyList<string> Vendors()
        {
            var all = new List<string>();
            foreach (var a in ComputeLoad.Adapters()) { all.Add(VendorOf(a.Desc.VendorId)); Marshal.Release(a.Pointer); }
            return all.Where(v => v != null).Distinct().ToList();
        }

        static string VendorOf(int id) { return id == 0x10DE ? "nvidia" : id == 0x1002 || id == 0x1022 ? "amd" : id == 0x8086 ? "intel" : null; }

        static string DriverOf(IRegistry reg, string name)
        {
            try
            {
                foreach (var k in reg.GetSubKeyNames(Class).Where(k => k.Length == 4))
                    if (string.Equals(reg.GetValue(Class + "\\" + k, "DriverDesc") as string, name, StringComparison.OrdinalIgnoreCase)) return reg.GetValue(Class + "\\" + k, "DriverVersion") as string;
            }
            catch (Exception e) when (e is System.Security.SecurityException || e is UnauthorizedAccessException || e is System.IO.IOException) { }
            return null;
        }
    }
}
