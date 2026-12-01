using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using OpTicX.Engine.Catalog;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace OpTicX.Engine.Drivers
{
    public class DriverNoteSide
    {
        public LocalizedText Pros { get; set; }
        public LocalizedText Cons { get; set; }
    }

    public class DriverNote
    {
        public LocalizedText Name { get; set; }
        public LocalizedText Summary { get; set; }
        public DriverNoteSide Gaming { get; set; }
        public DriverNoteSide Laptop { get; set; }
        public DriverNoteSide OldPc { get; set; }
    }

    public class DriverVendor
    {
        public List<string> Aliases { get; set; }
        public DriverNote Note { get; set; }
    }

    public class DriverNotesData
    {
        public Dictionary<string, DriverVendor> Vendors { get; set; }
        public Dictionary<string, DriverNote> Classes { get; set; }
        public Dictionary<string, DriverNote> VendorClasses { get; set; }
        public DriverNote Generic { get; set; }
    }

    public enum DriverNoteLevel { VendorClass, Vendor, Class, Generic }

    public class DriverNoteMatch
    {
        public DriverNote Note { get; set; }
        public DriverNoteLevel Level { get; set; }
    }

    public class DriverNotes
    {
        static LocalizedText T(string es, string en) { return new LocalizedText { Es = es, En = en }; }
        static DriverNoteSide None() { return new DriverNoteSide { Pros = T("Sin notas para este caso.", "No notes for this case."), Cons = T("Sin notas para este caso.", "No notes for this case.") }; }

        public static readonly DriverNote BuiltInGeneric = new DriverNote
        {
            Name = T("Otro dispositivo", "Other device"),
            Summary = T("Driver de un dispositivo sin notas propias de OpTicX.", "Driver for a device OpTicX has no specific notes for."),
            Gaming = None(), Laptop = None(), OldPc = None(),
        };

        public DriverNotesData Data { get; private set; }

        // One compiled whole-word regex per alias, in vendor order (VendorOf runs once per driver row).
        readonly List<KeyValuePair<string, Regex>> aliases = new List<KeyValuePair<string, Regex>>();

        DriverNotes(DriverNotesData d)
        {
            Data = d;
            foreach (var kv in d.Vendors)
            {
                if (kv.Value.Aliases == null) continue;
                foreach (var a in kv.Value.Aliases)
                    if (!string.IsNullOrEmpty(a))
                        aliases.Add(new KeyValuePair<string, Regex>(kv.Key, new Regex("(?<![A-Za-z0-9])" + Regex.Escape(a) + "(?![A-Za-z0-9])",
                            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)));
            }
        }

        static Dictionary<string, T> Ci<T>(Dictionary<string, T> src)
        {
            var d = new Dictionary<string, T>(StringComparer.OrdinalIgnoreCase);
            if (src != null) foreach (var kv in src) if (kv.Value != null) d[kv.Key] = kv.Value;
            return d;
        }

        // Rebuilds the dictionaries case-insensitive; vendors keep their insertion order for VendorOf.
        public static DriverNotes From(DriverNotesData data)
        {
            data = data ?? new DriverNotesData();
            var vendors = new Dictionary<string, DriverVendor>(StringComparer.OrdinalIgnoreCase);
            if (data.Vendors != null) foreach (var kv in data.Vendors) if (kv.Value != null) vendors[kv.Key] = kv.Value;
            return new DriverNotes(new DriverNotesData
            {
                Vendors = vendors, Classes = Ci(data.Classes), VendorClasses = Ci(data.VendorClasses), Generic = data.Generic,
            });
        }

        // Missing or invalid file -> only the built-in generic note, never throws.
        public static DriverNotes Load(string file)
        {
            try
            {
                return From(new DeserializerBuilder().WithNamingConvention(HyphenatedNamingConvention.Instance).Build()
                    .Deserialize<DriverNotesData>(File.ReadAllText(file)));
            }
            catch (Exception) { return From(null); }
        }

        public string VendorOf(string provider)
        {
            if (string.IsNullOrEmpty(provider)) return null;
            foreach (var a in aliases) if (a.Value.IsMatch(provider)) return a.Key;
            return null;
        }

        // The brand's own note, or null when the provider is no known brand or the brand has no note.
        public DriverNote VendorNote(string provider)
        {
            var vendor = VendorOf(provider);
            DriverVendor v;
            return vendor != null && Data.Vendors.TryGetValue(vendor, out v) ? v.Note : null;
        }

        public DriverNote ClassNote(string typeKey)
        {
            DriverNote n = null;
            if (typeKey != null) Data.Classes.TryGetValue(typeKey, out n);
            return n;
        }

        // brand + type, then type, then brand, then generic: the type note fits a device better than a broad brand note.
        public DriverNoteMatch Find(string provider, string typeKey)
        {
            var vendor = VendorOf(provider);
            DriverNote n;
            if (vendor != null && typeKey != null)
            {
                if (Data.VendorClasses.TryGetValue(vendor + "|" + typeKey, out n)) return M(n, DriverNoteLevel.VendorClass);
            }
            if ((n = ClassNote(typeKey)) != null) return M(n, DriverNoteLevel.Class);
            DriverVendor v;
            if (vendor != null && Data.Vendors.TryGetValue(vendor, out v) && v.Note != null) return M(v.Note, DriverNoteLevel.Vendor);
            return M(Data.Generic ?? BuiltInGeneric, DriverNoteLevel.Generic);
        }

        static DriverNoteMatch M(DriverNote n, DriverNoteLevel l) { return new DriverNoteMatch { Note = n, Level = l }; }
    }
}
