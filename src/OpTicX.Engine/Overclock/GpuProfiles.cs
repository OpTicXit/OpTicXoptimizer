using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using OpTicX.Engine.Overclock.Macm;

namespace OpTicX.Engine.Overclock
{
    /// <summary>Five graphics card profiles, one per MSI Afterburner slot: each a share of the limit this PC already proved stable.</summary>
    public static class GpuProfiles
    {
        /// <summary>Share of the verified headroom per slot (slot 1 = factory, slot 5 = the verified limit itself).</summary>
        public static readonly int[] Percent = { 0, 25, 50, 75, 100 };
        /// <summary>Keys a profile sets. The temperature limit is never raised, so it is not here.</summary>
        public static readonly string[] Keys = { "CoreBoost", "MemoryBoost", "PowerLimit" };

        /// <summary>The highest value of each key that passed a test (Stable step). Null when nothing was verified yet: analyze first.</summary>
        public static Dictionary<string, int> Verified(GpuStepState st)
        {
            var found = new Dictionary<string, int>();
            foreach (var s in st?.Steps ?? new List<GpuStep>())
                if (s.Status == StepStatus.Stable)
                    foreach (var kv in s.Values.Where(kv => Keys.Contains(kv.Key)))
                        found[kv.Key] = found.TryGetValue(kv.Key, out var v) ? Math.Max(v, kv.Value) : kv.Value;
            return found.Count == 0 ? null : found;
        }

        /// <summary>Values of one slot: factory plus the slot's share of (verified − factory), inside the card's range. Clocks rounded down to whole MHz.</summary>
        public static Dictionary<string, int> For(MacmGpu gpu, IDictionary<string, int> verified, int slot)
        {
            var pct = Percent[slot - 1];
            var values = new Dictionary<string, int>();
            foreach (var kv in verified)
            {
                var c = gpu.Control(kv.Key);
                if (c == null || !c.Available) continue;
                var top = Math.Max(c.Default, kv.Value); // a verified value below factory never lowers the card
                long v = c.Default + (long)(top - c.Default) * pct / 100;
                if (kv.Key != "PowerLimit") v = c.Default + (v - c.Default) / 1000 * 1000;
                values[kv.Key] = (int)Math.Max(c.Min, Math.Min(c.Max, v));
            }
            return values;
        }
    }

    /// <summary>Writes a profile into MSI Afterburner's own slot file (Profiles\&lt;GPU id&gt;.cfg, sections [Profile1]…[Profile5]).</summary>
    public static class AfterburnerProfiles
    {
        static readonly Dictionary<string, string> CfgKey = new Dictionary<string, string> { { "CoreBoost", "CoreClkBoost" }, { "MemoryBoost", "MemClkBoost" }, { "PowerLimit", "PowerLimit" } };

        public static string File(string afterburnerExe, string gpuId) => Path.Combine(Path.GetDirectoryName(afterburnerExe), "Profiles", gpuId + ".cfg");

        /// <summary>Sets the slot's keys and leaves every other line as it was. The first write keeps a copy of the original file next to it.</summary>
        public static void Write(string path, int slot, IDictionary<string, int> values)
        {
            if (slot < 1 || slot > 5) throw new ArgumentOutOfRangeException(nameof(slot));
            var enc = Encoding.Default; // Afterburner writes ANSI ini files
            var lines = System.IO.File.Exists(path) ? System.IO.File.ReadAllLines(path, enc).ToList() : new List<string>();
            var backup = path + ".opticx-backup";
            if (System.IO.File.Exists(path) && !System.IO.File.Exists(backup)) System.IO.File.Copy(path, backup);
            System.IO.File.WriteAllLines(path, Set(lines, "Profile" + slot, values), enc);
        }

        public static List<string> Set(List<string> lines, string section, IDictionary<string, int> values)
        {
            var keys = new Dictionary<string, string> { { "Format", "2" } };
            foreach (var kv in values) if (CfgKey.TryGetValue(kv.Key, out var k)) keys[k] = kv.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (keys.ContainsKey("CoreClkBoost")) keys["VFCurve"] = ""; // a saved curve would override the core offset

            var start = lines.FindIndex(l => l.Trim().Equals("[" + section + "]", StringComparison.OrdinalIgnoreCase));
            if (start < 0)
            {
                var result = new List<string>(lines);
                if (result.Count > 0 && result[result.Count - 1].Trim() != "") result.Add("");
                result.Add("[" + section + "]");
                result.AddRange(keys.Select(kv => kv.Key + "=" + kv.Value));
                return result;
            }
            var end = lines.FindIndex(start + 1, l => l.TrimStart().StartsWith("[", StringComparison.Ordinal));
            if (end < 0) end = lines.Count;
            var body = lines.Skip(start + 1).Take(end - start - 1).ToList();
            foreach (var kv in keys)
            {
                var i = body.FindIndex(l => l.Split('=')[0].Trim().Equals(kv.Key, StringComparison.OrdinalIgnoreCase));
                if (i >= 0) body[i] = kv.Key + "=" + kv.Value;
                else
                {
                    var last = body.FindLastIndex(l => l.Trim() != "");
                    body.Insert(last + 1, kv.Key + "=" + kv.Value);
                }
            }
            return lines.Take(start + 1).Concat(body).Concat(lines.Skip(end)).ToList();
        }
    }
}
