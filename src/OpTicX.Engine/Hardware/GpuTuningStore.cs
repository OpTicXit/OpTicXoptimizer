using System;
using System.Globalization;
using System.IO;
using System.Linq;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Hardware
{
    /// <summary>What OpTicX set the graphics card's power limit to, and what it was before. Reversible: Undo puts the earlier value back. Nothing here touches firmware or the temperature limit.</summary>
    public class GpuTuningStore
    {
        const string Head = "gpu-power";
        readonly Lazy<IGpuPower> found;
        IGpuPower driver => found.Value;
        readonly string file;
        readonly Action<string> ensureDir;

        public GpuTuningStore(IGpuPower driver, string file, Action<string> ensureDir = null) : this(() => driver, file, ensureDir) { }
        /// <summary>find runs the first time the card is needed, not at start-up.</summary>
        public GpuTuningStore(Func<IGpuPower> find, string file, Action<string> ensureDir = null)
        {
            found = new Lazy<IGpuPower>(find); this.file = file; this.ensureDir = ensureDir ?? (d => Directory.CreateDirectory(d));
        }

        public bool Available => driver != null && driver.Available;
        public string Vendor => driver?.Vendor;
        /// <summary>The percentage OpTicX applied, or null if it changed nothing.</summary>
        public int? Applied { get; private set; }
        /// <summary>True when the card's current value is no longer what OpTicX applied (someone else moved it).</summary>
        public bool Changed { get; private set; }

        public GpuPowerRange Read()
        {
            var saved = Load();
            var r = driver.Read();
            Changed = r != null && saved != null && r.Current != saved.Item2;
            return r;
        }

        /// <summary>Sets the power limit (a percentage inside the card's range) and remembers what it was before, so it can be undone.</summary>
        public void Apply(int percent)
        {
            if (!Available) throw new InvalidOperationException("no graphics card to tune");
            var r = driver.Read() ?? throw new InvalidOperationException("this card does not expose a power limit");
            var saved = Load();
            // Still as OpTicX left it → keep the real original; otherwise the value now is the new original.
            var before = saved != null && saved.Item2 == r.Current ? saved.Item1 : r.Current;
            var target = Math.Max(r.Min, Math.Min(r.Max, percent));
            // Written down before the card is touched: a crash halfway still leaves the way back.
            Save(before, target);
            try { Put(target); }
            catch
            {
                if (driver.Read()?.Current == r.Current) { if (saved == null) Forget(); else Save(saved.Item1, saved.Item2); }
                throw;
            }
            if (target == before) Forget();
        }

        /// <summary>Puts back the value from before OpTicX, then forgets it. Left alone if someone moved it since.</summary>
        public void Undo()
        {
            if (!File.Exists(file)) return; // nothing of ours: the driver is not even looked for
            var saved = Load();
            if (saved == null) return;
            var r = driver.Read() ?? throw new InvalidOperationException("the power limit could not be read");
            if (r.Current == saved.Item2) Put(saved.Item1);
            Forget();
        }

        void Put(int percent)
        {
            driver.Set(percent);
            if (driver.Read()?.Current != percent) throw new InvalidOperationException("the driver did not take the power limit");
        }

        public void Forget() { if (File.Exists(file)) File.Delete(file); Applied = null; Changed = false; }

        Tuple<int, int> Load() // before, applied
        {
            Applied = null;
            if (!File.Exists(file)) return null;
            var lines = File.ReadAllLines(file);
            if (lines.Length < 2 || lines[0] != Head + "\t" + driver?.Vendor) return null;
            var p = lines[1].Split('\t');
            if (p.Length != 2 || !int.TryParse(p[0], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var b) || !int.TryParse(p[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var a)) return null;
            Applied = a;
            return Tuple.Create(b, a);
        }

        void Save(int before, int applied)
        {
            ensureDir(Path.GetDirectoryName(file));
            File.WriteAllLines(file + ".new", new[] { Head + "\t" + driver.Vendor, string.Format(CultureInfo.InvariantCulture, "{0}\t{1}", before, applied) });
            if (File.Exists(file)) File.Replace(file + ".new", file, null); else File.Move(file + ".new", file);
            Applied = applied; Changed = false;
        }
    }
}
