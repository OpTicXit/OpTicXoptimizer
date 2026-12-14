using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using OpTicX.Engine.Catalog;
using YamlDotNet.Serialization;

namespace OpTicX.Engine.Install
{
    // What each profile did the last time the app ran, as one "profile=hash" line each. After an update it tells
    // whether the user's profile really changed (settings added, removed or with other values; texts don't count).
    public static class ProfileSeen
    {
        public static string Hash(Catalog.Catalog catalog, string profile)
        {
            var yaml = new SerializerBuilder().ConfigureDefaultValuesHandling(DefaultValuesHandling.OmitNull).Build();
            var text = string.Concat(catalog.Tweaks.Where(t => t.Type == "toggle" && t.Profiles != null && t.Profiles.Contains(profile))
                .OrderBy(t => t.Id, StringComparer.Ordinal).Select(t => t.Id + "\n" + yaml.Serialize(t.Changes)));
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", "");
        }

        // Nothing recorded yet = not changed: the review is only opened when there is something new to show.
        public static bool Changed(string file, Catalog.Catalog catalog, string profile)
        {
            try
            {
                var seen = File.ReadAllLines(file).FirstOrDefault(l => l.StartsWith(profile + "=", StringComparison.Ordinal));
                return seen != null && seen.Substring(profile.Length + 1).Trim() != Hash(catalog, profile);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return false; }
        }

        public static void Save(string file, Catalog.Catalog catalog, Action<string> ensureDir = null)
        {
            (ensureDir ?? (d => Directory.CreateDirectory(d)))(Path.GetDirectoryName(file));
            File.WriteAllLines(file, CatalogValidator.KnownProfiles.Select(p => p + "=" + Hash(catalog, p)));
        }
    }
}
