using System;
using System.Collections.Generic;
using System.IO;
using OpTicX.Engine.Catalog;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace OpTicX.Engine.Overclock
{
    public class RamPartPattern
    {
        public string Brand { get; set; }
        public string Regex { get; set; }        // has a named group "mts"
        public int Multiplier { get; set; } = 1; // speed = int(mts) * Multiplier; 0 counts as 1
    }

    public class OverclockContent
    {
        public List<string> UnlockedCpuPatterns { get; set; } = new List<string>();
        public List<RamPartPattern> RamPartPatterns { get; set; } = new List<RamPartPattern>();
        public Dictionary<string, LocalizedText> Guides { get; set; } = new Dictionary<string, LocalizedText>();

        public static OverclockContent Empty => new OverclockContent();

        // Missing or invalid file -> empty content, never throws.
        public static OverclockContent Load(string file)
        {
            try
            {
                var c = new DeserializerBuilder().WithNamingConvention(HyphenatedNamingConvention.Instance).Build()
                    .Deserialize<OverclockContent>(File.ReadAllText(file));
                if (c == null) return Empty;
                c.UnlockedCpuPatterns = c.UnlockedCpuPatterns ?? new List<string>();
                c.RamPartPatterns = c.RamPartPatterns ?? new List<RamPartPattern>();
                c.Guides = c.Guides ?? new Dictionary<string, LocalizedText>();
                return c;
            }
            catch (Exception) { return Empty; }
        }
    }
}
