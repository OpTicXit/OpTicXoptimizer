using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Engine;

namespace OpTicX.Engine.Tools
{
    // One line that differs between two photos. Null = not there in that photo.
    public class SnapshotDiff { public string Kind, Name, Before, After; }

    /// <summary>
    /// A photo of the system, read only: how each service starts, which programs start with Windows and the state of every
    /// catalog option. Compared later it shows what changed, whoever changed it (OpTicX, another tool or Windows Update).
    /// </summary>
    public static class Snapshots
    {
        const string Format = "yyyyMMdd-HHmmss";
        const int Kept = 20;

        // Photos live next to the log; null when there is no log.
        public static string DirFor(string logFile) => logFile == null ? null : Path.Combine(Path.GetDirectoryName(logFile), "snapshots");

        // Keys are "kind|name": service, startup, option.
        public static SortedDictionary<string, string> Take(IServiceList services, IStartupItems startup, IEnumerable<TweakDefinition> catalog, Func<TweakDefinition, TweakState> detect)
        {
            var map = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            void Add(string key, string value) => map[Clean(key)] = Clean(value); // cleaned here so a fresh photo matches a saved one
            foreach (var s in services?.List() ?? new ServiceItem[0]) Add("service|" + s.Name, s.Start);
            foreach (var i in startup?.List() ?? new StartupItem[0]) Add("startup|" + i.Where + " · " + i.Name, i.Enabled ? "on" : "off");
            foreach (var t in catalog ?? new TweakDefinition[0])
                try { Add("option|" + t.Id, detect(t).ToString()); }
                catch (Exception) { Add("option|" + t.Id, "unreadable"); } // one odd option does not spoil the photo
            return map;
        }

        public static string Save(string dir, DateTime now, IDictionary<string, string> map)
        {
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, now.ToString(Format, CultureInfo.InvariantCulture) + ".txt");
            File.WriteAllLines(path, map.Select(p => p.Key + "\t" + p.Value));
            foreach (var old in All(dir).Skip(Kept)) try { File.Delete(old); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            return path;
        }

        static string Clean(string s) => (s ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');

        public static SortedDictionary<string, string> Load(string path)
        {
            var map = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var l in File.ReadLines(path)) { var i = l.IndexOf('\t'); if (i > 0) map[l.Substring(0, i)] = l.Substring(i + 1); }
            return map;
        }

        // Newest first.
        public static IReadOnlyList<string> All(string dir) => !Directory.Exists(dir) ? new string[0]
            : Directory.GetFiles(dir, "????????-??????.txt").OrderByDescending(f => Path.GetFileName(f), StringComparer.Ordinal).ToList();

        public static DateTime? TakenAt(string path) =>
            DateTime.TryParseExact(Path.GetFileNameWithoutExtension(path), Format, CultureInfo.InvariantCulture, DateTimeStyles.None, out var at) ? at : (DateTime?)null;

        public static IReadOnlyList<SnapshotDiff> Compare(IDictionary<string, string> before, IDictionary<string, string> after)
        {
            var list = new List<SnapshotDiff>();
            foreach (var key in before.Keys.Union(after.Keys, StringComparer.OrdinalIgnoreCase).OrderBy(k => k, StringComparer.OrdinalIgnoreCase))
            {
                before.TryGetValue(key, out var b); after.TryGetValue(key, out var a);
                if (string.Equals(a, b, StringComparison.Ordinal)) continue;
                var i = key.IndexOf('|');
                list.Add(new SnapshotDiff { Kind = key.Substring(0, i), Name = key.Substring(i + 1), Before = b, After = a });
            }
            return list;
        }
    }
}
