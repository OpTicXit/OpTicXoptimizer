using System;
using System.Collections.Generic;
using System.IO;
using OpTicX.Engine.Catalog;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace OpTicX.Engine.Power
{
    public class PowerNote
    {
        public LocalizedText Text { get; set; }
        public LocalizedText Recommended { get; set; }
        public string Risk { get; set; } // low|medium|high
    }

    public class PowerNotes
    {
        readonly Dictionary<string, PowerNote> _notes;
        PowerNotes(Dictionary<string, PowerNote> n) { _notes = n; }

        // Missing or invalid file -> empty notes, never throws.
        public static PowerNotes Load(string file)
        {
            try
            {
                var raw = new DeserializerBuilder().WithNamingConvention(HyphenatedNamingConvention.Instance).Build()
                    .Deserialize<Dictionary<string, PowerNote>>(File.ReadAllText(file));
                var d = new Dictionary<string, PowerNote>(StringComparer.OrdinalIgnoreCase);
                if (raw != null) foreach (var kv in raw) if (kv.Value != null) d[kv.Key] = kv.Value;
                return new PowerNotes(d);
            }
            catch (Exception) { return new PowerNotes(new Dictionary<string, PowerNote>(StringComparer.OrdinalIgnoreCase)); }
        }

        public bool TryGet(string settingGuid, out PowerNote note)
        {
            note = null;
            return settingGuid != null && _notes.TryGetValue(settingGuid, out note);
        }
    }
}
