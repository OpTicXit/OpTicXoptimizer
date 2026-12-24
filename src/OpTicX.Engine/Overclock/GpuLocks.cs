using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Overclock
{
    /// <summary>Clocks held through NVIDIA's own library, and the power limit in watts. The driver cannot be asked what is held, so OpTicX writes it down; a restart lets go of everything.</summary>
    public class GpuLocks
    {
        // Same names as the rows of the page.
        public const string CoreMin = "LockMin", CoreMax = "LockMax", Memory = "LockMemory", Power = "PowerCap";
        public static readonly string[] Keys = { CoreMin, CoreMax, Memory, Power };
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        readonly IGpuClocks driver;
        readonly string file;
        readonly Func<DateTime> bootUtc;
        readonly Action<string> log, ensureDir;
        public GpuLocks(IGpuClocks driver, string file, Func<DateTime> bootUtc, Action<string> log, Action<string> ensureDir)
        { this.driver = driver; this.file = file; this.bootUtc = bootUtc; this.log = log ?? (_ => { }); this.ensureDir = ensureDir ?? (d => Directory.CreateDirectory(d)); }

        public GpuClockRange Range(string gpuId) => driver.Read(gpuId);

        /// <summary>Value now of each setting this card offers. Free clocks = the ends of the range; memory is 0 or 1.</summary>
        public Dictionary<string, int> Now(string gpuId, GpuClockRange r)
        {
            var v = Factory(r);
            if (r?.PowerNow != null) v[Power] = r.PowerNow.Value;
            foreach (var kv in Load(gpuId)) if (v.ContainsKey(kv.Key) && kv.Key != Power) v[kv.Key] = kv.Value;
            return v;
        }

        public static Dictionary<string, int> Factory(GpuClockRange r)
        {
            var v = new Dictionary<string, int>();
            if (r?.CoreMax != null) { v[CoreMin] = r.CoreMin.Value; v[CoreMax] = r.CoreMax.Value; }
            if (r?.MemoryMax != null) v[Memory] = 0;
            if (r?.PowerDefault != null) v[Power] = r.PowerDefault.Value;
            return v;
        }

        /// <summary>Null when everything was set, or why not. Values not given stay as they are.</summary>
        public string Apply(string gpuId, GpuClockRange r, IDictionary<string, int> values)
        {
            var now = Now(gpuId, r); var next = new Dictionary<string, int>(now);
            foreach (var kv in values.Where(kv => now.ContainsKey(kv.Key))) next[kv.Key] = kv.Value;
            string error = null;
            if (next.ContainsKey(CoreMin) && (next[CoreMin] != now[CoreMin] || next[CoreMax] != now[CoreMax]))
            {
                int min = Math.Max(r.CoreMin.Value, next[CoreMin]), max = Math.Min(r.CoreMax.Value, next[CoreMax]);
                if (min > max) return "minimum above maximum";
                var e = min == r.CoreMin && max == r.CoreMax ? driver.FreeCore(gpuId) : driver.LockCore(gpuId, min, max);
                if (e == null) Save(gpuId, next, CoreMin, CoreMax);
                error = e;
            }
            if (next.ContainsKey(Memory) && next[Memory] != now[Memory])
            {
                var e = next[Memory] == 0 ? driver.FreeMemory(gpuId) : driver.LockMemory(gpuId, r.MemoryMax.Value);
                if (e == null) Save(gpuId, next, Memory);
                error = error ?? e;
            }
            if (next.ContainsKey(Power) && next[Power] != now[Power]) error = error ?? driver.SetPower(gpuId, Math.Max(r.PowerMin.Value, Math.Min(r.PowerMax.Value, next[Power])));
            log("gpu locks | " + gpuId + " | " + string.Join(", ", values.Select(kv => kv.Key + "=" + kv.Value)) + " | " + (error ?? "ok"));
            return error;
        }

        /// <summary>Lets go of everything, whether or not it was written down.</summary>
        public string Reset(string gpuId, GpuClockRange r)
        {
            if (r == null) return null;
            var now = Now(gpuId, r); var f = Factory(r);
            return now.All(kv => f[kv.Key] == kv.Value) ? null : Apply(gpuId, r, f);
        }

        Dictionary<string, int> Load(string gpuId)
        {
            var v = new Dictionary<string, int>();
            try
            {
                if (!File.Exists(file) || File.GetLastWriteTimeUtc(file) < bootUtc()) return v; // from before the restart: already gone
                foreach (var p in File.ReadAllLines(file).Select(l => l.Split('\t')).Where(p => p.Length == 3 && p[0] == gpuId))
                    if (int.TryParse(p[2], NumberStyles.Integer, Inv, out var n)) v[p[1]] = n;
            }
            catch (Exception e) { log("gpu locks | not read | " + e.Message); }
            return v;
        }

        void Save(string gpuId, Dictionary<string, int> next, params string[] keys)
        {
            try
            {
                var others = File.Exists(file) && File.GetLastWriteTimeUtc(file) >= bootUtc() ? File.ReadAllLines(file).Where(l => !l.StartsWith(gpuId + "\t", StringComparison.Ordinal)) : new string[0];
                var mine = Load(gpuId); foreach (var k in keys) mine[k] = next[k];
                var all = others.Concat(mine.Select(kv => gpuId + "\t" + kv.Key + "\t" + kv.Value.ToString(Inv))).ToList();
                ensureDir(Path.GetDirectoryName(file)); File.WriteAllLines(file, all);
            }
            catch (Exception e) { log("gpu locks | not saved | " + e.Message); }
        }
    }
}
