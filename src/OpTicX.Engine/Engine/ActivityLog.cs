using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace OpTicX.Engine.Engine
{
    public enum ActivityKind { Apply, Revert, ProfileChange, PlaybookInstall, RevertAll }

    public class ActivityEntry { public DateTime At { get; set; } public ActivityKind Kind { get; set; } public string Target { get; set; } public bool Ok { get; set; } public string Detail { get; set; } }

    // One line per event: yyyy-MM-ddTHH:mm:ss, Kind, target, ok|fail, detail, separated by tabs.
    public class ActivityLog
    {
        const string Stamp = "yyyy-MM-ddTHH:mm:ss";
        readonly string path;
        readonly Action<string> ensureDir;

        public ActivityLog(string path, Action<string> ensureDir = null)
        { this.path = path; this.ensureDir = ensureDir ?? (d => Directory.CreateDirectory(d)); }

        static string Clean(string s) => (s ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');

        // Never throws: the activity list is a courtesy, it must not change what an operation reports.
        public void Append(ActivityKind kind, string target, bool ok, string detail = null)
        {
            try
            {
                ensureDir(Path.GetDirectoryName(path));
                File.AppendAllText(path, string.Join("\t", DateTime.Now.ToString(Stamp, CultureInfo.InvariantCulture), kind, Clean(target), ok ? "ok" : "fail", Clean(detail)) + Environment.NewLine);
            }
            catch { }
        }

        // Newest first; malformed lines are skipped.
        public IReadOnlyList<ActivityEntry> ReadLast(int n)
        {
            var list = new List<ActivityEntry>();
            try
            {
                if (!File.Exists(path)) return list;
                foreach (var line in File.ReadAllLines(path).Reverse())
                {
                    var p = line.Split('\t');
                    if (p.Length != 5 || (p[3] != "ok" && p[3] != "fail")
                        || !DateTime.TryParseExact(p[0], Stamp, CultureInfo.InvariantCulture, DateTimeStyles.None, out var at)
                        || !Enum.TryParse(p[1], out ActivityKind kind) || !Enum.IsDefined(typeof(ActivityKind), kind)) continue;
                    list.Add(new ActivityEntry { At = at, Kind = kind, Target = p[2], Ok = p[3] == "ok", Detail = p[4] });
                    if (list.Count >= n) break;
                }
            }
            catch { }
            return list;
        }
    }
}
