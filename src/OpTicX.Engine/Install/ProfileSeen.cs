using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using OpTicX.Engine.Catalog;
using YamlDotNet.Serialization;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Install
{
    // What each profile did the last time the app ran, as one "profile=hash|id,id,…" line each (older versions wrote
    // only the hash). After an update it tells whether the user's profile really changed (settings added, removed or
    // with other values; texts don't count) and which settings are new in it.
    public static class ProfileSeen
    {
        public static string Hash(Catalog.Catalog catalog, string profile)
        {
            var yaml = new SerializerBuilder().ConfigureDefaultValuesHandling(DefaultValuesHandling.OmitNull).Build();
            var text = string.Concat(Members(catalog, profile).Select(t => t.Id + "\n" + yaml.Serialize(t.Changes)));
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", "");
        }

        static IEnumerable<TweakDefinition> Members(Catalog.Catalog catalog, string profile) =>
            catalog.Tweaks.Where(t => t.Type == "toggle" && t.Profiles != null && t.Profiles.Contains(profile)).OrderBy(t => t.Id, StringComparer.Ordinal);

        static string Line(string file, string profile)
        {
            try { return File.ReadAllLines(file).FirstOrDefault(l => l.StartsWith(profile + "=", StringComparison.Ordinal))?.Substring(profile.Length + 1).Trim(); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return null; }
        }

        /// <summary>Settings the profile has now and did not have last time, but not the ones that come unticked: those are the user's call. Null when unknown (nothing recorded, or written by a version without the list).</summary>
        public static IReadOnlyList<string> Added(string file, Catalog.Catalog catalog, string profile)
        {
            var line = Line(file, profile);
            var bar = line?.IndexOf('|') ?? -1;
            if (bar < 0) return null;
            var before = new HashSet<string>(line.Substring(bar + 1).Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries), StringComparer.Ordinal);
            return Members(catalog, profile).Where(t => !t.OptIn).Select(t => t.Id).Where(id => !before.Contains(id)).ToList();
        }

        // Nothing recorded yet = not changed: the review is only opened when there is something new to show.
        public static bool Changed(string file, Catalog.Catalog catalog, string profile)
        {
            var seen = Line(file, profile);
            return seen != null && seen.Split('|')[0] != Hash(catalog, profile);
        }

        public static void Save(string file, Catalog.Catalog catalog, Action<string> ensureDir = null)
        {
            (ensureDir ?? (d => Directory.CreateDirectory(d)))(Path.GetDirectoryName(file));
            SafeFile.WriteLines(file, CatalogValidator.KnownProfiles.Select(p => p + "=" + Hash(catalog, p) + "|" + string.Join(",", Members(catalog, p).Select(t => t.Id))));
        }
    }
}
