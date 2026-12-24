using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace OpTicX.Engine.Overclock
{
    // Public properties: YamlDotNet serializes these.
    public class GpuPreset
    {
        public string GpuId { get; set; }
        public string Name { get; set; }
        public Dictionary<string, int> Values { get; set; } = new Dictionary<string, int>();
        public List<int> Curve { get; set; }
        public GpuSettings ToSettings() => new GpuSettings { Values = new Dictionary<string, int>(Values ?? new Dictionary<string, int>()), Curve = Curve?.ToArray() };
    }

    /// <summary>The settings the user saved with a name, per card.</summary>
    public class GpuPresets
    {
        public const int Max = 10;
        readonly string file;
        readonly Action<string> ensureDir, log;
        List<GpuPreset> all;

        public GpuPresets(string file, Action<string> log, Action<string> ensureDir) { this.file = file; this.log = log ?? (_ => { }); this.ensureDir = ensureDir ?? (d => Directory.CreateDirectory(d)); }

        List<GpuPreset> All
        {
            get
            {
                if (all != null) return all;
                try { all = File.Exists(file) ? new DeserializerBuilder().WithNamingConvention(HyphenatedNamingConvention.Instance).IgnoreUnmatchedProperties().Build().Deserialize<List<GpuPreset>>(File.ReadAllText(file)) : null; }
                catch (Exception e) { log("gpu presets | not read | " + e.Message); try { File.Copy(file, file + ".bak", true); } catch { } }
                return all = (all ?? new List<GpuPreset>()).Where(p => p?.GpuId != null && !string.IsNullOrWhiteSpace(p.Name)).ToList();
            }
        }

        public IReadOnlyList<GpuPreset> For(string gpuId) => All.Where(p => p.GpuId == gpuId).ToList();

        /// <summary>Same name = replaced. False when there are already ten.</summary>
        public bool Save(GpuPreset p)
        {
            var i = All.FindIndex(x => x.GpuId == p.GpuId && string.Equals(x.Name, p.Name, StringComparison.CurrentCultureIgnoreCase));
            if (i < 0 && For(p.GpuId).Count >= Max) return false;
            if (i < 0) All.Add(p); else All[i] = p;
            Write();
            return true;
        }

        public void Delete(GpuPreset p) { if (All.Remove(p)) Write(); }

        void Write()
        {
            ensureDir(Path.GetDirectoryName(file));
            File.WriteAllText(file + ".new", new SerializerBuilder().WithNamingConvention(HyphenatedNamingConvention.Instance).Build().Serialize(All));
            if (File.Exists(file)) File.Replace(file + ".new", file, null); else File.Move(file + ".new", file);
        }
    }
}
