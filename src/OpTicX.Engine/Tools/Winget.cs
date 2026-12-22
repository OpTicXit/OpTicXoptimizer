using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.SystemAccess;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace OpTicX.Engine.Tools
{
    public class ProgramItem
    {
        public string Id { get; set; }        // exact winget id
        public string Name { get; set; }
        public string Publisher { get; set; }
        public string Url { get; set; }       // official page, used when winget is missing
        public string Group { get; set; }     // boost | browsers | games | chat | tools | hardware | runtimes
        public string For { get; set; }       // only on a PC with this: nvidia | amd | ryzen | apo; null = every PC
        public bool Link { get; set; }        // not in winget: only its official page
        public LocalizedText What { get; set; }
    }

    public class ProgramList
    {
        public List<ProgramItem> Items { get; set; } = new List<ProgramItem>();

        // Missing or invalid file -> empty list, never throws. An entry without a clean id or an https page is dropped.
        public static ProgramList Load(string file)
        {
            try
            {
                var l = new DeserializerBuilder().WithNamingConvention(HyphenatedNamingConvention.Instance).Build().Deserialize<ProgramList>(File.ReadAllText(file));
                l.Items = (l.Items ?? new List<ProgramItem>()).Where(i => i != null && Winget.IsId(i.Id) && i.Name != null && i.Publisher != null && i.Group != null && i.What != null
                    && Uri.TryCreate(i.Url, UriKind.Absolute, out var u) && u.Scheme == "https").ToList();
                return l;
            }
            catch (Exception) { return new ProgramList(); }
        }
    }

    /// <summary>Installs from winget's own source. winget checks the hash of every download and refuses one that does not match.</summary>
    public class Winget
    {
        readonly ICommandRunner _run;
        readonly string _exe;
        public Winget(ICommandRunner run, string exe) { _run = run; _exe = exe; }

        public static bool IsId(string id) => id != null && Regex.IsMatch(id, @"^[A-Za-z0-9][A-Za-z0-9.+_-]{1,100}$", RegexOptions.CultureInvariant);

        const string Packages = @"HKCU\Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages";

        // The copy in Program Files\WindowsApps, which only Windows can write. Never the per-user link: any program could replace it and we run as administrator.
        public static string FindExe(IRegistry reg, Func<string, bool> exists)
        {
            var safe = Path.Combine(Environment.GetEnvironmentVariable("ProgramW6432") ?? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WindowsApps");
            try
            {
                foreach (var n in reg.GetSubKeyNames(Packages).Where(n => Regex.IsMatch(n, "^Microsoft\\.DesktopAppInstaller_[0-9.]+_(x64|arm64)__8wekyb3d8bbwe$", RegexOptions.IgnoreCase)))
                {
                    var exe = Path.Combine(safe, n, "winget.exe"); // the name is checked above; the folder in the registry is not used because the user can edit it
                    if (exists(exe)) return exe;
                }
            }
            catch (Exception) { }
            return null;
        }

        public bool Available => _exe != null;
        /// <summary>Installers that came on the OpTicX ISO: used first, they need neither winget nor internet.</summary>
        public OpTicX.Engine.Install.OfflinePrograms Offline { get; set; }
        public bool NeedsInternet(string id) => Offline?.Has(id) != true;

        /// <summary>Ids already installed, from winget's own export. Empty when it cannot be read.</summary>
        public HashSet<string> Installed()
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (_exe == null) return set;
            var file = Path.Combine(Path.GetTempPath(), "opticx-winget-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                _run.Run(_exe, "export -o \"" + file + "\" --source winget --accept-source-agreements --disable-interactivity"); // non-zero when some app is unknown: the file is still good
                if (File.Exists(file))
                    foreach (Match m in Regex.Matches(File.ReadAllText(file), "\"PackageIdentifier\"\\s*:\\s*\"([^\"]+)\"")) set.Add(m.Groups[1].Value);
            }
            catch (Exception) { }
            finally { try { File.Delete(file); } catch (Exception) { } }
            return set;
        }

        /// <summary>Installs one program. The user must have accepted its licence first. Null = done; else a text key or code.</summary>
        public string Install(string id)
        {
            if (!NeedsInternet(id)) return Offline.Install(id);
            if (_exe == null) return "missing";
            if (!IsId(id)) throw new ArgumentException("Bad program id");
            // Battle.net installs nowhere unless it is told where.
            var where = id == "Blizzard.BattleNet" ? " --location \"" + Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Battle.net") + "\"" : "";
            var code = _run.Run(_exe, "install --id " + id + where + " --exact --source winget --silent --accept-package-agreements --accept-source-agreements --disable-interactivity").ExitCode;
            switch (unchecked((uint)code))
            {
                case 0: case 0x8A15002B: case 0x8A150061: return null; // done, no newer version, already installed
                case 0x8A150011: return "hash";
                case 0x8A15010B: case 0x8A15010A: return null; // done, restart needed to finish
                default: return "0x" + unchecked((uint)code).ToString("X8");
            }
        }
    }
}
