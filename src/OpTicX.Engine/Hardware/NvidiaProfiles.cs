using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using OpTicX.Engine.Backup;
using OpTicX.Engine.Changes;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Hardware
{
    public enum GpuTier { Entry, Mid, High }

    public class NvidiaCard
    {
        public string Series { get; set; }   // 600 … 50, mx
        public string Model { get; set; }    // «RTX 3050»
        public bool Laptop { get; set; }
        public GpuTier Tier { get; set; }
        public string Id => Model + (Laptop ? "|laptop" : "");
        public bool Rtx => Series == "20" || Series == "30" || Series == "40" || Series == "50";
    }

    /// <summary>Global driver profiles made for each GeForce card. The values and numbers are NVIDIA's (NvApiDriverSettings.h).
    /// What changes with the card: DLSS and frame generation by series, how much image quality it can carry by tier.</summary>
    public static class NvidiaProfiles
    {
        public static readonly string[] Modes = { "latency", "performance", "quality" };
        public static readonly string[] Series = { "50", "40", "30", "20", "16", "10", "900", "800", "700", "600", "mx" };

        // Desktop / laptop, slowest first.
        static readonly Dictionary<string, string[]> Models = new Dictionary<string, string[]>
        {
            ["50"] = new[] { "RTX 5050,RTX 5060,RTX 5060 Ti,RTX 5070,RTX 5070 Ti,RTX 5080,RTX 5090 D,RTX 5090", "RTX 5050,RTX 5060,RTX 5070,RTX 5070 Ti,RTX 5080,RTX 5090" },
            ["40"] = new[] { "RTX 4060,RTX 4060 Ti,RTX 4070,RTX 4070 SUPER,RTX 4070 Ti,RTX 4070 Ti SUPER,RTX 4080,RTX 4080 SUPER,RTX 4090 D,RTX 4090", "RTX 4050,RTX 4060,RTX 4070,RTX 4080,RTX 4090" },
            ["30"] = new[] { "RTX 3050,RTX 3060,RTX 3060 Ti,RTX 3070,RTX 3070 Ti,RTX 3080,RTX 3080 Ti,RTX 3090,RTX 3090 Ti", "RTX 3050,RTX 3050 Ti,RTX 3060,RTX 3070,RTX 3070 Ti,RTX 3080,RTX 3080 Ti" },
            ["20"] = new[] { "RTX 2060,RTX 2060 SUPER,RTX 2070,RTX 2070 SUPER,RTX 2080,RTX 2080 SUPER,RTX 2080 Ti,TITAN RTX", "RTX 2050,RTX 2060,RTX 2070,RTX 2070 SUPER,RTX 2080,RTX 2080 SUPER" },
            ["16"] = new[] { "GTX 1630,GTX 1650,GTX 1650 SUPER,GTX 1660,GTX 1660 SUPER,GTX 1660 Ti", "GTX 1650,GTX 1650 Ti,GTX 1660 Ti" },
            ["10"] = new[] { "GT 1010,GT 1030,GTX 1050,GTX 1050 Ti,GTX 1060,GTX 1070,GTX 1070 Ti,GTX 1080,GTX 1080 Ti,TITAN X (Pascal),TITAN Xp", "GTX 1050,GTX 1050 Ti,GTX 1060,GTX 1070,GTX 1080" },
            ["900"] = new[] { "GTX 950,GTX 960,GTX 970,GTX 980,GTX 980 Ti,GTX TITAN X", "910M,920M,920MX,930M,930MX,940M,940MX,GTX 950M,GTX 960M,GTX 965M,GTX 970M,GTX 980M,GTX 980" },
            ["800"] = new[] { "", "810M,820M,830M,840M,GTX 850M,GTX 860M,GTX 870M,GTX 880M" },
            ["700"] = new[] { "GT 705,GT 710,GT 720,GT 730,GT 740,GTX 745,GTX 750,GTX 750 Ti,GTX 760,GTX 760 Ti,GTX 770,GTX 780,GTX 780 Ti,GTX TITAN,GTX TITAN Black,GTX TITAN Z", "705M,710M,GT 720M,GT 730M,GT 735M,GT 740M,GT 745M,GT 750M,GT 755M,GTX 760M,GTX 765M,GTX 770M,GTX 780M" },
            ["600"] = new[] { "GT 610,GT 620,GT 630,GT 635,GT 640,GTX 645,GTX 650,GTX 650 Ti,GTX 650 Ti BOOST,GTX 660,GTX 660 Ti,GTX 670,GTX 680,GTX 690", "610M,GT 620M,GT 625M,GT 630M,GT 635M,GT 640M,GT 645M,GT 650M,GTX 660M,GTX 670M,GTX 670MX,GTX 675M,GTX 675MX,GTX 680M,GTX 680MX" },
            ["mx"] = new[] { "", "MX110,MX130,MX150,MX230,MX250,MX330,MX350,MX450,MX550,MX570" },
        };

        public static readonly IReadOnlyList<NvidiaCard> Cards = Series.SelectMany(s => Models[s].SelectMany((list, i) => list.Split(',').Where(m => m.Length > 0)
            .Select(m => new NvidiaCard { Series = s, Model = m, Laptop = i == 1, Tier = TierOf(s, m, i == 1) }))).ToList();

        // From the two last digits, against what is strong in each series; a laptop chip carries less than the desktop one of the same name.
        static GpuTier TierOf(string series, string model, bool laptop)
        {
            if (series == "mx" || series == "800" || series == "600") return GpuTier.Entry;
            int mid = series == "700" ? 80 : series == "900" ? 70 : 60, high = series == "30" || series == "40" || series == "50" ? 70 : series == "10" || series == "20" ? 80 : 999;
            var n = model.Contains("TITAN") ? 90 : int.Parse(Regex.Match(model, @"\d+").Value, CultureInfo.InvariantCulture) % 100;
            if (laptop) { high += 10; if (n < 60) return GpuTier.Entry; }
            return n >= high ? GpuTier.High : n >= mid ? GpuTier.Mid : GpuTier.Entry;
        }

        /// <summary>The card Windows names; null when it is not in the list. Up to the GTX 16 a laptop chip has the desktop name, so the PC decides.</summary>
        public static NvidiaCard Find(string name, bool laptopPc)
        {
            if (string.IsNullOrWhiteSpace(name) || name.IndexOf("Quadro", StringComparison.OrdinalIgnoreCase) >= 0) return null;
            var laptop = Regex.IsMatch(name, "Laptop|Max-Q", RegexOptions.IgnoreCase);
            var key = Key(Regex.Replace(name, @"NVIDIA|GeForce|\bLaptop\b|\bGPU\b|with Max-Q Design|Max-Q|\(TM\)|\(R\)|\b\d+ ?GB\b|\bv2\b", "", RegexOptions.IgnoreCase));
            var same = Cards.Where(c => Key(c.Model) == key).ToList();
            return same.FirstOrDefault(c => c.Laptop == (laptop || laptopPc)) ?? same.FirstOrDefault();
        }
        static string Key(string s) => Regex.Replace(s, @"[\s()]", "").ToUpperInvariant();

        /// <summary>Every setting of a profile, neutral ones included: applying one over another leaves nothing of the first.</summary>
        public static IReadOnlyList<KeyValuePair<string, uint>> Settings(NvidiaCard card, string mode)
        {
            if (!Modes.Contains(mode)) throw new ArgumentException("Unknown mode " + mode);
            bool fast = mode == "performance", nice = mode == "quality", entry = card.Tier == GpuTier.Entry;
            var cheap = fast || mode == "latency" && entry; // a weak card is the one that makes you wait
            var l = new List<KeyValuePair<string, uint>>();
            void Add(string name, uint value) => l.Add(new KeyValuePair<string, uint>(name, value));

            Add("PRERENDERLIMIT", mode == "latency" ? 1u : 0);          // 0 = the game decides, the most FPS
            Add("VSYNCMODE", nice ? 0x60925292u : 0x08416747);
            Add("FRL_FPS", 0);
            Add("REFRESH_RATE_OVERRIDE", 1);
            Add("PREFERRED_PSTATE", nice ? 5u : 1);
            Add("OGL_THREAD_CONTROL", 0);
            Add("PS_SHADERDISKCACHE", 1);
            Add("PS_SHADERDISKCACHE_MAX_SIZE", uint.MaxValue);
            Add("ANSEL_ALLOW", nice ? 1u : 0);

            Add("QUALITY_ENHANCEMENTS", nice ? 0xfffffff6 : cheap ? 20u : 10);
            Add("ANISO_MODE_SELECTOR", nice || cheap ? 1u : 0);
            Add("ANISO_MODE_LEVEL", nice ? (entry ? 8u : 16) : 1);
            Add("PS_TEXFILTER_ANISO_OPTS2", cheap ? 1u : 0);
            Add("PS_TEXFILTER_BILINEAR_IN_ANISO", cheap ? 1u : 0);
            Add("PS_TEXFILTER_DISABLE_TRILIN_SLOPE", nice ? 1u : 0);    // 1 = without the shortcut
            Add("PS_TEXFILTER_NO_NEG_LODBIAS", nice ? 1u : 0);

            Add("FXAA_ENABLE", 0);
            var shade = !nice || entry ? 0u : card.Tier == GpuTier.High ? 3u : 2;
            Add("AO_MODE", shade); Add("AO_MODE_ACTIVE", shade > 0 ? 1u : 0);
            Add("AA_MODE_GAMMACORRECTION", nice ? 2u : 0);
            Add("AA_MODE_REPLAY", !nice || entry ? 0 : card.Tier == GpuTier.High ? 0x24u : 0x14);
            Add("MAXWELL_B_SAMPLE_INTERLEAVE", fast && HasMfaa(card) ? 1u : 0);

            if (!card.Rtx) return l;
            // NVIDIA: models L and M weigh more on the RTX 20 and 30, which lack FP8; K is the one it advises there and for the quality modes.
            var modern = card.Series == "40" || card.Series == "50";
            Add("NGX_DLSS_SR_OVERRIDE", 1);
            Add("NGX_DLSS_SR_OVERRIDE_RENDER_PRESET_SELECTION", fast && modern ? 13u : 11);
            Add("NGX_DLSS_SR_MODE", fast ? 0u : 3);                     // 3 = what the game asks
            Add("NGX_DLSS_RR_OVERRIDE", nice ? 1u : 0);
            Add("NGX_DLSS_RR_OVERRIDE_RENDER_PRESET_SELECTION", !nice ? 0 : modern ? 0xffffffu : 5);
            Add("NGX_DLSS_RR_MODE", fast ? 0u : 3);
            if (!modern) return l;
            Add("NGX_DLSS_FG_OVERRIDE", fast ? 1u : 0);
            if (card.Series != "50") return l;
            Add("NGX_DLSSG_MODE", fast ? 2u : 0);
            Add("NGX_DLSSG_MULTI_FRAME_COUNT", fast ? 3u : 0);          // frames added: 3 = 4x
            return l;
        }

        // From the second Maxwell on.
        static bool HasMfaa(NvidiaCard c) => c.Rtx || c.Series == "16" || c.Series == "10" || c.Series == "900" && (!c.Laptop || Regex.IsMatch(c.Model, "965M|97|98"));

        /// <summary>The file NVIDIA Profile Inspector imports, with the same settings OpTicX writes.</summary>
        public static byte[] Nip(NvidiaCard card, string mode)
        {
            using (var m = new MemoryStream())
            {
                using (var w = XmlWriter.Create(m, new XmlWriterSettings { Encoding = Encoding.Unicode, Indent = true }))
                {
                    w.WriteStartDocument(); w.WriteStartElement("ArrayOfProfile"); w.WriteStartElement("Profile");
                    w.WriteElementString("ProfileName", "Base Profile"); w.WriteStartElement("Executeables"); w.WriteEndElement(); w.WriteStartElement("Settings");
                    foreach (var s in Settings(card, mode))
                    {
                        w.WriteStartElement("ProfileSetting");
                        w.WriteElementString("SettingNameInfo", s.Key);
                        w.WriteElementString("SettingID", NvidiaSettingChange.Ids[s.Key].ToString(CultureInfo.InvariantCulture));
                        w.WriteElementString("SettingValue", s.Value.ToString(CultureInfo.InvariantCulture));
                        w.WriteElementString("ValueType", "Dword");
                        w.WriteEndElement();
                    }
                    w.WriteEndDocument();
                }
                return m.ToArray();
            }
        }
    }

    /// <summary>The profile in use. What each setting had before is written down before the driver is touched.</summary>
    public class NvidiaProfileStore
    {
        class Saved { public string Before, Applied; }
        readonly INvidiaDriver driver;
        readonly string file;
        readonly Action<string> ensureDir;

        /// <summary>What OpTicX last left in each setting, shared with the catalog: it tells the user's own changes from the ones the driver undid.</summary>
        public KeptValues Kept { get; set; }
        static string Key(string name) => "nvidia:" + name;

        public NvidiaProfileStore(INvidiaDriver driver, string file, Action<string> ensureDir = null) { this.driver = driver; this.file = file; this.ensureDir = ensureDir ?? (d => Directory.CreateDirectory(d)); }

        public bool Available => driver != null && driver.Available;
        public string CardId { get; private set; }
        public string Mode { get; private set; }
        /// <summary>Settings changed by someone else since.</summary>
        public int Changed { get; private set; }
        /// <summary>Settings the user changed afterwards in the catalog: those win over the profile.</summary>
        public int Yours { get; private set; }

        public void Read()
        {
            var saved = Load(); Changed = Yours = 0;
            if (CardId == null || !Available) return;
            foreach (var s in saved)
            {
                var now = Now(s.Key);
                if (now == s.Value.Applied) continue;
                if (Kept?.Get(Scope.Machine, Key(s.Key)) == now) Yours++; else Changed++;
            }
        }

        /// <summary>The value the profile in use wants for a change of the catalog ("nvidia:NAME"); null = no profile, or it has no say.</summary>
        public string Wanted(string key)
        {
            if (!key.StartsWith("nvidia:", StringComparison.Ordinal)) return null;
            lock (file)
            {
                var stamp = File.Exists(file) ? File.GetLastWriteTimeUtc(file).Ticks : 0;
                if (wanted == null || stamp != wantedStamp) { string c = CardId, m = Mode; wanted = Load().ToDictionary(s => s.Key, s => s.Value.Applied); CardId = c; Mode = m; wantedStamp = stamp; }
                return wanted.TryGetValue(key.Substring(7), out var v) ? v : null;
            }
        }
        Dictionary<string, string> wanted;
        long wantedStamp;

        /// <summary>Puts back what a new driver undid, and leaves what the user changed. Returns how many settings.</summary>
        public int Keep()
        {
            var saved = Load(); var back = 0;
            if (CardId == null || !Available) return 0;
            foreach (var s in saved)
            {
                var now = Now(s.Key);
                var left = Kept?.Get(Scope.Machine, Key(s.Key));
                // Applied by a version that kept no notes: from now on there is one.
                if (left == null && now == s.Value.Applied) Kept?.Set(Scope.Machine, Key(s.Key), now);
                if (now == s.Value.Applied || left != s.Value.Applied) continue;
                try { driver.Set(NvidiaSettingChange.Ids[s.Key], uint.Parse(s.Value.Applied, CultureInfo.InvariantCulture)); back++; }
                catch (InvalidOperationException) { } // the new driver does not know it
            }
            return back;
        }

        /// <summary>The driver already has every setting of this profile, whoever put them there.</summary>
        public bool Has(NvidiaCard card, string mode) => Available && NvidiaProfiles.Settings(card, mode).All(s => Now(s.Key) == Text(s.Value));

        /// <summary>The settings this driver does not take: an old one does not know them all.</summary>
        public IReadOnlyList<string> Apply(NvidiaCard card, string mode)
        {
            if (!Available) throw new InvalidOperationException("no NVIDIA driver");
            var old = Load(); var next = new Dictionary<string, Saved>();
            var wanted = NvidiaProfiles.Settings(card, mode);
            foreach (var s in wanted)
            {
                var now = Now(s.Key);
                // Still as the last profile left it: what counts is what was there before that one.
                next[s.Key] = new Saved { Before = old.TryGetValue(s.Key, out var o) && o.Applied == now ? o.Before : now, Applied = Text(s.Value) };
            }
            var gone = old.Where(o => !next.ContainsKey(o.Key)).ToList();
            Save(card.Id, mode, next.Concat(gone));
            var refused = new List<string>();
            foreach (var g in gone) Restore(g.Key, g.Value);
            foreach (var s in wanted)
            {
                if (Now(s.Key) == Text(s.Value)) continue;
                try { driver.Set(NvidiaSettingChange.Ids[s.Key], s.Value); }
                catch (InvalidOperationException) { refused.Add(s.Key); next.Remove(s.Key); }
            }
            if (next.Count == 0) { Forget(); throw new InvalidOperationException("the NVIDIA driver took none of the settings"); }
            Save(card.Id, mode, next);
            foreach (var g in gone) Kept?.Remove(Scope.Machine, Key(g.Key));
            Kept?.Set(Scope.Machine, next.Select(s => new KeyValuePair<string, string>(Key(s.Key), s.Value.Applied)).ToList());
            return refused;
        }

        /// <summary>Puts back what was there. A setting changed since then is left alone and stays written down until Forget.</summary>
        public void Undo()
        {
            var left = Load();
            if (left.Count == 0) return;
            string card = CardId, mode = Mode;
            foreach (var s in left.ToList()) if (Restore(s.Key, s.Value)) { left.Remove(s.Key); Kept?.Remove(Scope.Machine, Key(s.Key)); }
            Save(card, mode, left);
        }

        public void Forget() { if (File.Exists(file)) File.Delete(file); CardId = Mode = null; Changed = Yours = 0; }

        bool Restore(string name, Saved s)
        {
            if (Now(name) != s.Applied) return false;
            driver.Set(NvidiaSettingChange.Ids[name], s.Before == Values.Absent ? (uint?)null : uint.Parse(s.Before, CultureInfo.InvariantCulture));
            return true;
        }

        string Now(string name) { var v = driver.Get(NvidiaSettingChange.Ids[name]); return v == null ? Values.Absent : Text(v.Value); }
        static string Text(uint v) => v.ToString(CultureInfo.InvariantCulture);

        Dictionary<string, Saved> Load()
        {
            var d = new Dictionary<string, Saved>(); CardId = Mode = null;
            if (!File.Exists(file)) return d;
            var lines = File.ReadAllLines(file);
            var head = lines.Length > 0 ? lines[0].Split('\t') : new string[0];
            if (head.Length != 2) return d;
            CardId = head[0]; Mode = head[1];
            foreach (var p in lines.Skip(1).Select(l => l.Split('\t')).Where(p => p.Length == 3 && NvidiaSettingChange.Ids.ContainsKey(p[0]) && (p[1] == Values.Absent || uint.TryParse(p[1], out _)) && uint.TryParse(p[2], out _)))
                d[p[0]] = new Saved { Before = p[1], Applied = p[2] };
            return d;
        }

        void Save(string card, string mode, IEnumerable<KeyValuePair<string, Saved>> saved)
        {
            ensureDir(Path.GetDirectoryName(file));
            File.WriteAllLines(file + ".new", new[] { card + "\t" + mode }.Concat(saved.Select(s => s.Key + "\t" + s.Value.Before + "\t" + s.Value.Applied)));
            if (File.Exists(file)) File.Replace(file + ".new", file, null); else File.Move(file + ".new", file);
            CardId = card; Mode = mode; Changed = Yours = 0;
        }
    }
}
