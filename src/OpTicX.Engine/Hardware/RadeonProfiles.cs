using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using OpTicX.Engine.Backup;
using OpTicX.Engine.Changes;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Hardware
{
    /// <summary>The Radeon settings OpTicX knows and the three ready-made mixes. The driver itself says which ones each card has.</summary>
    public static class RadeonProfiles
    {
        public static readonly string[] Modes = { "latency", "performance", "quality" };
        /// <summary>All of them, in the order they are shown.</summary>
        public static readonly string[] Names = { "antilag", "vsync", "esync", "limit", "boost", "rsr", "frames", "tess", "aniso", "sharpen", "mlaa", "chill" };

        /// <summary>The three set the same names: going from one to another leaves nothing of the first.
        /// Frame generation and sharpening are left to taste: the first adds delay, the second changes the picture.</summary>
        public static IReadOnlyDictionary<string, int> Settings(string mode)
        {
            bool fast = mode == "performance", fine = mode == "quality";
            return new Dictionary<string, int>
            {
                ["antilag"] = 1, ["chill"] = 0, ["boost"] = fast ? 1 : 0, ["rsr"] = fast ? 1 : 0, ["esync"] = 0, ["vsync"] = fine ? 1 : 0,
                ["limit"] = 0, ["mlaa"] = 0, ["aniso"] = fine ? 16 : 0, ["tess"] = fast ? RadeonDriver.TessLevel + 8 : fine ? 1 : 0,
            };
        }

        public static IReadOnlyList<int> Choices(string name, RadeonState s)
        {
            switch (name)
            {
                case "vsync": return new[] { 0, 1, 2, 3 };
                case "aniso": return new[] { 0, 2, 4, 8, 16 };
                case "tess": return new[] { 0, 1, 101, 102, 104, 106, 108, 116, 132, 164 };
                case "limit": return new[] { 0, 60, 90, 117, 120, 141, 144, 162, 165, 237, 240, 357, 360 }.Where(f => f == 0 || s.MaxFps == 0 || f >= s.MinFps && f <= s.MaxFps)
                    .Concat(new[] { s.Values.TryGetValue("limit", out var now) ? now : 0 }).Distinct().OrderBy(f => f).ToList();
                default: return new[] { 0, 1 };
            }
        }
    }

    /// <summary>What OpTicX changed in the Radeon driver. What each setting had before is written down before the driver is touched.</summary>
    public class RadeonStore
    {
        class Saved { public int Before, Applied; }
        const string Head = "radeon";
        readonly IRadeonDriver driver;
        readonly string file;
        readonly Action<string> ensureDir;
        /// <summary>Notes of what OpTicX left on; forgotten when Windows goes back to a restore point.</summary>
        public KeptValues Kept { get; set; }
        const string KeptKey = "radeon";

        public RadeonStore(IRadeonDriver driver, string file, Action<string> ensureDir = null) { this.driver = driver; this.file = file; this.ensureDir = ensureDir ?? (d => Directory.CreateDirectory(d)); }

        public bool Available => driver != null && driver.Available;
        /// <summary>The profile in use; "" = settings chosen one by one; null = nothing changed.</summary>
        public string Mode { get; private set; }
        /// <summary>Settings changed by someone else since.</summary>
        public int Changed { get; private set; }

        public RadeonState Read()
        {
            var saved = Load(); var s = driver.Read();
            Changed = saved.Count(x => s.Values.TryGetValue(x.Key, out var now) && now != x.Value.Applied);
            return s;
        }

        /// <summary>Puts back what a new driver undid. Returns how many settings.</summary>
        public int Keep()
        {
            if (!Available) return 0;
            var saved = Load();
            if (saved.Count == 0) return 0;
            var now = driver.Read().Values;
            var lost = saved.Where(x => now.TryGetValue(x.Key, out var n) && n != x.Value.Applied).ToList();
            if (lost.Count == 0) { if (Kept?.Get(Scope.Machine, KeptKey) == null) Kept?.Set(Scope.Machine, KeptKey, "on"); return 0; }
            if (Kept?.Get(Scope.Machine, KeptKey) == null) return 0;
            driver.Set(InOrder(lost.Select(x => new KeyValuePair<string, int>(x.Key, x.Value.Applied))));
            var after = driver.Read().Values;
            return lost.Count(x => after.TryGetValue(x.Key, out var n) && n == x.Value.Applied);
        }

        /// <summary>The settings this card has but did not take.</summary>
        public IReadOnlyList<string> Apply(string mode) => Write(RadeonProfiles.Settings(mode), mode);

        /// <summary>One setting on its own. A profile that wanted something else is no longer that profile.</summary>
        public bool Set(string name, int value)
        {
            Load();
            var keeps = !string.IsNullOrEmpty(Mode) && (!RadeonProfiles.Settings(Mode).TryGetValue(name, out var wanted) || wanted == value);
            return Write(new Dictionary<string, int> { [name] = value }, keeps ? Mode : "").Count == 0;
        }

        IReadOnlyList<string> Write(IReadOnlyDictionary<string, int> wanted, string mode)
        {
            if (!Available) throw new InvalidOperationException("no AMD driver");
            var saved = Load();
            var before = driver.Read().Values;
            var mine = wanted.Where(w => before.ContainsKey(w.Key)).ToList();
            if (mine.Count == 0) throw new InvalidOperationException("the AMD driver has none of these settings");
            // Still as OpTicX left it: what counts is what was there before that.
            int Original(string k) => saved.TryGetValue(k, out var o) && o.Applied == before[k] ? o.Before : before[k];
            var next = saved.ToDictionary(x => x.Key, x => x.Value);
            foreach (var w in mine) next[w.Key] = new Saved { Before = Original(w.Key), Applied = w.Value };
            Save(mode, next);
            driver.Set(InOrder(mine.Where(w => before[w.Key] != w.Value)));
            // Some settings turn others off by themselves: those are written down too, as they ended up.
            var now = driver.Read().Values;
            var refused = mine.Where(w => now.TryGetValue(w.Key, out var n) && n != w.Value).Select(w => w.Key).ToList();
            next = saved.Where(x => !now.ContainsKey(x.Key)).ToDictionary(x => x.Key, x => x.Value);
            foreach (var n in now)
            {
                if (!before.ContainsKey(n.Key)) continue;
                if (n.Value == before[n.Key]) { if (saved.TryGetValue(n.Key, out var kept)) next[n.Key] = kept; }
                else next[n.Key] = new Saved { Before = Original(n.Key), Applied = n.Value };
            }
            Save(mode, next.Where(x => x.Value.Before != x.Value.Applied));
            Kept?.Set(Scope.Machine, KeptKey, "on");
            return refused;
        }

        /// <summary>Puts back what was there. A setting changed since then is left alone and stays written down until Forget.</summary>
        public void Undo()
        {
            var saved = Load();
            if (saved.Count == 0) return;
            var mode = Mode; var now = driver.Read().Values;
            var back = saved.Where(s => now.TryGetValue(s.Key, out var n) && n == s.Value.Applied).ToList();
            driver.Set(InOrder(back.Select(s => new KeyValuePair<string, int>(s.Key, s.Value.Before))));
            var after = driver.Read().Values;
            var failed = back.Where(s => after.TryGetValue(s.Key, out var n) && n != s.Value.Before).Select(s => s.Key).ToList();
            Save(mode, saved.Where(s => failed.Contains(s.Key) || back.All(b => b.Key != s.Key)));
            if (failed.Count > 0) throw new InvalidOperationException("the AMD driver did not take back: " + string.Join(", ", failed));
        }

        public void Forget() { if (File.Exists(file)) File.Delete(file); Mode = null; Changed = 0; Kept?.Remove(Scope.Machine, KeptKey); }

        public void ClearShaders() => driver.ClearShaders();

        // What is turned off goes first: the driver does not allow some of them together.
        static IEnumerable<KeyValuePair<string, int>> InOrder(IEnumerable<KeyValuePair<string, int>> v) => v.OrderBy(x => x.Value == 0 ? 0 : 1).ToList();

        Dictionary<string, Saved> Load()
        {
            var d = new Dictionary<string, Saved>(); Mode = null;
            if (!File.Exists(file)) return d;
            var lines = File.ReadAllLines(file);
            var head = lines.Length > 0 ? lines[0].Split('\t') : new string[0];
            if (head.Length != 2 || head[0] != Head || head[1] != "" && !RadeonProfiles.Modes.Contains(head[1])) return d;
            Mode = head[1];
            foreach (var p in lines.Skip(1).Select(l => l.Split('\t')))
                if (p.Length == 3 && RadeonProfiles.Names.Contains(p[0]) && int.TryParse(p[1], NumberStyles.None, CultureInfo.InvariantCulture, out var b) && int.TryParse(p[2], NumberStyles.None, CultureInfo.InvariantCulture, out var a))
                    d[p[0]] = new Saved { Before = b, Applied = a };
            return d;
        }

        void Save(string mode, IEnumerable<KeyValuePair<string, Saved>> saved)
        {
            var all = saved.ToList();
            if (all.Count == 0 && mode == "") { Forget(); return; }
            ensureDir(Path.GetDirectoryName(file));
            File.WriteAllLines(file + ".new", new[] { Head + "\t" + mode }.Concat(all.Select(s => string.Format(CultureInfo.InvariantCulture, "{0}\t{1}\t{2}", s.Key, s.Value.Before, s.Value.Applied))));
            if (File.Exists(file)) File.Replace(file + ".new", file, null); else File.Move(file + ".new", file);
            Mode = mode; Changed = 0;
        }
    }
}
