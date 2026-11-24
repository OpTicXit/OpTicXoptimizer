using System;
using System.Collections.Generic;
using System.Linq;

namespace OpTicX.Engine.Catalog
{
    public static class CatalogValidator
    {
        public static readonly string[] KnownProfiles = { "seguro", "competitivo", "extremo" };
        static readonly string[] RegistryKinds = { "dword", "qword", "string" };

        static bool Blank(string s) => string.IsNullOrWhiteSpace(s);

        public static IReadOnlyList<string> Validate(Catalog catalog)
        {
            var errors = new List<string>();
            var seen = new HashSet<string>();
            foreach (var t in catalog.Tweaks)
            {
                var id = t.Id;
                Action<string> err = m => errors.Add(id + ": " + m);

                if (!seen.Add(id)) err("duplicate id");
                if (Blank(t.Group)) err("missing group");

                if (Blank(t.Name?.Es) || Blank(t.Name?.En) || Blank(t.Does?.Es) || Blank(t.Does?.En)) err("missing text");
                if (t.Risk != "low" && (Blank(t.Tradeoff?.Es) || Blank(t.Tradeoff?.En))) err("missing tradeoff");

                var profiles = t.Profiles ?? new List<string>();
                foreach (var p in profiles.Where(p => !KnownProfiles.Contains(p))) err("unknown profile '" + p + "'");
                if ((profiles.Contains("seguro") && !(profiles.Contains("competitivo") && profiles.Contains("extremo")))
                    || (profiles.Contains("competitivo") && !profiles.Contains("extremo")))
                    err("profiles not cumulative");
                if (t.Risk == "high" && (profiles.Contains("seguro") || profiles.Contains("competitivo"))) err("high risk outside extremo");

                var changes = t.Changes ?? new List<ChangeSpec>();
                if (t.Type == "toggle" && changes.Count == 0) err("toggle has no changes");

                foreach (var c in changes)
                {
                    var specs = new object[] { c.Registry, c.Service, c.Task, c.Bcd, c.PowerScheme, c.PowerSetting }.Where(x => x != null).ToList();
                    if (specs.Count != 1) { err("change must have exactly one change type"); continue; }

                    string applied, def;
                    if (c.Registry != null) { applied = c.Registry.Applied; def = c.Registry.Default; }
                    else if (c.Service != null) { applied = c.Service.Applied; def = c.Service.Default; }
                    else if (c.Task != null) { applied = c.Task.Applied; def = c.Task.Default; }
                    else if (c.Bcd != null) { applied = c.Bcd.Applied; def = c.Bcd.Default; }
                    else if (c.PowerScheme != null) { applied = c.PowerScheme.Applied; def = c.PowerScheme.Default; }
                    else { applied = c.PowerSetting.Applied; def = c.PowerSetting.Default; }
                    if (string.IsNullOrEmpty(applied) || string.IsNullOrEmpty(def)) err("change missing applied/default");

                    if (c.Registry != null)
                    {
                        var path = c.Registry.Path ?? "";
                        if (!path.StartsWith(@"HKLM\") && !path.StartsWith(@"HKCU\")) err("bad registry hive");
                        if (!RegistryKinds.Contains(c.Registry.Kind)) err("bad registry kind");
                    }
                }
            }
            return errors;
        }
    }
}
