using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Tools
{
    /// <summary>One program Windows lists as installed: a classic one (its uninstall entry) or a Store app.</summary>
    public class InstalledApp
    {
        public string Id;            // registry path of its uninstall entry, or "appx:" + package full name
        public string Name, Publisher, Version, Folder, Uninstall;
        public long Bytes;
        public DateTime? Date;
        public bool Store;
        public string Package;       // Store: package full name
        public string Guard;         // text key of why OpTicX will not remove it; null = it can
    }

    /// <summary>Something an uninstalled program left behind.</summary>
    public class Leftover
    {
        public string Kind;          // folder, file, key, service, task, startup, firewall
        public string Path;          // folder or file path, registry path, service name, task path
        public string Detail = "";   // for a task: its file; for a startup or firewall value: its key
        public string Name;          // for a value: its name in that key
        public string Label;
        public string Shown => Label ?? Path;
    }

    /// <summary>Folders the scan looks in. Replaced by tests.</summary>
    public class AppRoots
    {
        public string ProgramFiles, ProgramFilesX86, ProgramData, Roaming, Local, LocalLow, StartMenu, UserStartMenu, Desktop, UserDesktop, Tasks, Windows, Packages;
        /// <summary>The user's own folders. A portable program can be registered in Downloads: that folder is never a leftover.</summary>
        public string[] Personal = new string[0];

        public static AppRoots FromWindows()
        {
            string F(Environment.SpecialFolder f) => Environment.GetFolderPath(f);
            var local = F(Environment.SpecialFolder.LocalApplicationData);
            return new AppRoots
            {
                ProgramFiles = Environment.GetEnvironmentVariable("ProgramW6432") ?? F(Environment.SpecialFolder.ProgramFiles),
                ProgramFilesX86 = F(Environment.SpecialFolder.ProgramFilesX86),
                ProgramData = F(Environment.SpecialFolder.CommonApplicationData),
                Roaming = F(Environment.SpecialFolder.ApplicationData), Local = local,
                LocalLow = Path.Combine(Path.GetDirectoryName(local) ?? local, "LocalLow"),
                StartMenu = F(Environment.SpecialFolder.CommonPrograms), UserStartMenu = F(Environment.SpecialFolder.Programs),
                Desktop = F(Environment.SpecialFolder.CommonDesktopDirectory), UserDesktop = F(Environment.SpecialFolder.DesktopDirectory),
                Windows = F(Environment.SpecialFolder.Windows), Tasks = Path.Combine(F(Environment.SpecialFolder.System), "Tasks"),
                Packages = Path.Combine(local, "Packages"),
                Personal = new[]
                {
                    F(Environment.SpecialFolder.MyDocuments), F(Environment.SpecialFolder.MyPictures), F(Environment.SpecialFolder.MyMusic), F(Environment.SpecialFolder.MyVideos),
                    F(Environment.SpecialFolder.CommonDocuments), Path.Combine(F(Environment.SpecialFolder.UserProfile), "Downloads"), Path.Combine(F(Environment.SpecialFolder.UserProfile), "Saved Games"),
                    Environment.GetEnvironmentVariable("OneDrive"),
                }.Where(p => !string.IsNullOrEmpty(p)).ToArray(),
            };
        }

        /// <summary>Where leftovers with the program's name are looked for.</summary>
        public IEnumerable<string> Named => new[] { ProgramFiles, ProgramFilesX86, ProgramData, Roaming, Local, LocalLow, StartMenu, UserStartMenu }.Where(r => !string.IsNullOrEmpty(r)).Distinct(StringComparer.OrdinalIgnoreCase);
        public IEnumerable<string> All => Named.Concat(new[] { Desktop, UserDesktop, Tasks, Windows, Packages }).Where(r => !string.IsNullOrEmpty(r));
    }

    /// <summary>The file system as the uninstaller sees it. Replaced by tests.</summary>
    public interface IAppFiles
    {
        bool FolderExists(string path);
        bool FileExists(string path);
        IReadOnlyList<string> Folders(string path);                 // direct subfolders; empty when missing
        IReadOnlyList<string> Files(string path, string pattern, bool deep); // empty when missing
        string ShortcutTarget(string lnk);                          // null when unreadable
        string ReadText(string file);                               // null when unreadable
        void CreateFolder(string path);
        void Copy(string file, string to);
        bool Recycle(string path);                                  // to the Recycle Bin; false = still there
        void CloseInside(string folder);                            // ends the programs running from it
        bool DeleteAtRestart(string path);                          // for what is in use: Windows deletes it, for good, before anything opens
    }

    public class WindowsAppFiles : IAppFiles
    {
        public bool FolderExists(string path) => Directory.Exists(path);
        public bool FileExists(string path) => File.Exists(path);
        public IReadOnlyList<string> Folders(string path) { try { return Directory.Exists(path) ? Directory.GetDirectories(path) : new string[0]; } catch (Exception) { return new string[0]; } }

        public IReadOnlyList<string> Files(string path, string pattern, bool deep)
        {
            var all = new List<string>();
            try
            {
                if (!Directory.Exists(path)) return all;
                all.AddRange(Directory.GetFiles(path, pattern));
                // A folder we may not read (or a link loop) only hides what is inside it.
                if (deep) foreach (var d in Directory.GetDirectories(path)) if ((new DirectoryInfo(d).Attributes & FileAttributes.ReparsePoint) == 0) all.AddRange(Files(d, pattern, true));
            }
            catch (Exception) { }
            return all;
        }

        public string ShortcutTarget(string lnk)
        {
            object shell = null, link = null;
            try
            {
                shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                link = shell.GetType().InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
                return link.GetType().InvokeMember("TargetPath", System.Reflection.BindingFlags.GetProperty, null, link, null) as string;
            }
            catch (Exception) { return null; }
            finally { if (link != null) Marshal.FinalReleaseComObject(link); if (shell != null) Marshal.FinalReleaseComObject(shell); }
        }

        public string ReadText(string file) { try { return File.ReadAllText(file); } catch (Exception) { return null; } }
        public void CreateFolder(string path) => Directory.CreateDirectory(path);
        public void Copy(string file, string to) => File.Copy(file, to, true);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Op64 { public IntPtr Window; public uint Func; public string From, To; public ushort Flags; public int Aborted; public IntPtr Map; public string Title; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 1)]
        struct Op32 { public IntPtr Window; public uint Func; public string From, To; public ushort Flags; public int Aborted; public IntPtr Map; public string Title; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHFileOperationW")] static extern int Op(ref Op64 op);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHFileOperationW")] static extern int Op(ref Op32 op);

        public bool Recycle(string path)
        {
            // Allow undo, no "are you sure" (the page asked), but Windows still warns before deleting for good something too big for the Recycle Bin.
            const ushort flags = 0x0040 | 0x0010 | 0x4000 | 0x0400 | 0x0004; // ALLOWUNDO | NOCONFIRMATION | WANTNUKEWARNING | NOERRORUI | SILENT
            var from = path + "\0\0";
            if (IntPtr.Size == 8) { var o = new Op64 { Func = 3, From = from, Flags = flags }; Op(ref o); }
            else { var o = new Op32 { Func = 3, From = from, Flags = flags }; Op(ref o); }
            return !Directory.Exists(path) && !File.Exists(path);
        }

        public void CloseInside(string folder)
        {
            var inside = folder.TrimEnd('\\') + "\\"; var me = System.Diagnostics.Process.GetCurrentProcess().Id;
            foreach (var p in System.Diagnostics.Process.GetProcesses())
                using (p)
                    try { if (p.Id != me && p.MainModule.FileName.StartsWith(inside, StringComparison.OrdinalIgnoreCase)) { p.Kill(); p.WaitForExit(3000); } }
                    catch (Exception) { } // protected, or gone meanwhile
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool MoveFileEx(string from, string to, uint flags);

        public bool DeleteAtRestart(string path)
        {
            try
            {
                if (File.Exists(path)) return MoveFileEx(path, null, 4);
                var d = new DirectoryInfo(path);
                if (!d.Exists) return true;
                var ok = true;
                // A link is removed as a link: what it points to is not this program's.
                if ((d.Attributes & FileAttributes.ReparsePoint) == 0)
                {
                    foreach (var f in d.GetFiles()) ok &= MoveFileEx(f.FullName, null, 4);
                    foreach (var s in d.GetDirectories()) ok &= DeleteAtRestart(s.FullName);
                }
                return MoveFileEx(path, null, 4) && ok;
            }
            catch (Exception) { return false; }
        }
    }

    /// <summary>Lists the installed programs. Reads only.</summary>
    public static class InstalledApps
    {
        public static readonly string[] Keys =
        {
            @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
            @"HKLM\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall",
            @"HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall",
        };

        // Pieces other programs or Windows need: removing them breaks more than the program itself.
        static readonly Regex Shared = new Regex(@"^Microsoft Visual C\+\+|\.NET|DirectX|WebView2|Windows (SDK|Software Development|Driver)|^Microsoft Edge|^Microsoft Update Health|^Update for|^Security Update|^Hotfix|^OpTicX|Visual Studio Installer|^Microsoft GameInput|^Gaming Services", RegexOptions.IgnoreCase);
        static readonly Regex Driver = new Regex(@"driver|controlador|chipset|\bInstall Manager\b", RegexOptions.IgnoreCase);
        static readonly Regex DriverMaker = new Regex(@"^(NVIDIA|Advanced Micro Devices|AMD|Intel|Realtek|Qualcomm|MediaTek|Synaptics|Elan|Broadcom|Marvell|Killer)", RegexOptions.IgnoreCase);
        static readonly string[] StoreKeep = { "Microsoft.WindowsStore", "Microsoft.DesktopAppInstaller", "Microsoft.StorePurchaseApp", "Microsoft.XboxIdentityProvider", "Microsoft.GamingServices", "Microsoft.Xbox.TCUI", "Microsoft.SecHealthUI", "Microsoft.Windows.Photos" };

        public static IReadOnlyList<InstalledApp> List(IRegistry reg, IAppFiles files, ICommandRunner ps)
        {
            var all = new List<InstalledApp>();
            foreach (var root in Keys)
                foreach (var sub in reg.GetSubKeyNames(root))
                {
                    var a = Read(reg, files, root + "\\" + sub);
                    if (a != null) all.Add(a);
                }
            if (ps != null) all.AddRange(Store(ps));
            // The same program in two places (32 and 64 bits, or machine and user): keep the first.
            return all.GroupBy(a => (a.Name + "|" + a.Version).ToLowerInvariant()).Select(g => g.First()).OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        public static InstalledApp Read(IRegistry reg, IAppFiles files, string key)
        {
            string S(string n) => (reg.GetValue(key, n) as string)?.Trim();
            var name = S("DisplayName");
            if (string.IsNullOrEmpty(name) || reg.GetValue(key, "SystemComponent") is int sc && sc == 1 || !string.IsNullOrEmpty(S("ParentKeyName"))
                || Regex.IsMatch(S("ReleaseType") ?? "", "update|hotfix", RegexOptions.IgnoreCase) || Regex.IsMatch(name, @"^KB\d+")) return null;
            var a = new InstalledApp { Id = key, Name = name, Publisher = S("Publisher") ?? "", Version = S("DisplayVersion") ?? "", Uninstall = S("UninstallString") };
            a.Folder = Clean(S("InstallLocation"));
            if (a.Folder == null)
            {
                // No folder written down: the one holding its icon, when that is a folder of its own.
                var icon = (S("DisplayIcon") ?? "").Split(',')[0].Trim('"', ' ');
                var dir = icon.Length > 0 ? Clean(Path.GetDirectoryName(icon)) : null;
                if (dir != null && !Regex.IsMatch(dir, @"\\(Installer|Package Cache|Common Files|System32|SysWOW64)(\\|$)", RegexOptions.IgnoreCase)) a.Folder = dir;
            }
            // "...\Android Studio\bin": the program's folder is the one above.
            if (a.Folder != null && Regex.IsMatch(Path.GetFileName(a.Folder), @"^(bin|app|apps|application|current|x64|x86|program)$", RegexOptions.IgnoreCase)) a.Folder = Clean(Path.GetDirectoryName(a.Folder)) ?? a.Folder;
            if (reg.GetValue(key, "EstimatedSize") is int kb && kb > 0) a.Bytes = (long)kb * 1024;
            if (DateTime.TryParseExact(S("InstallDate") ?? "", "yyyyMMdd", null, System.Globalization.DateTimeStyles.None, out var d)) a.Date = d;
            a.Guard = Shared.IsMatch(name) ? "Programs.Guard.Shared" : Driver.IsMatch(name) && DriverMaker.IsMatch(a.Publisher) ? "Programs.Guard.Driver"
                : string.IsNullOrEmpty(a.Uninstall) && a.Folder == null ? "Programs.Guard.Nothing" : null;
            return a;
        }

        internal static string Clean(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder)) return null;
            folder = folder.Trim().Trim('"').TrimEnd('\\');
            return Path.IsPathRooted(folder) && folder.Length > 3 ? folder : null;
        }

        const string StoreScript = "Get-AppxPackage -PackageTypeFilter Main | ? { -not $_.NonRemovable -and $_.SignatureKind -eq 'Store' } | % { $_.Name + '|' + $_.PackageFullName + '|' + $_.Publisher + '|' + $_.Version + '|' + $_.InstallLocation }";

        public static IEnumerable<InstalledApp> Store(ICommandRunner ps)
        {
            CommandResult r;
            try { r = PowerShell(ps, StoreScript); } catch (Exception) { yield break; }
            if (r.ExitCode != 0) yield break;
            foreach (var line in (r.Output ?? "").Split('\n'))
            {
                var p = line.Trim().Split('|');
                if (p.Length < 5 || !Package.IsMatch(p[1])) continue;
                var pub = Regex.Match(p[2], @"CN=([^,]+)").Groups[1].Value.Trim('"');
                var shown = p[0].Contains('.') ? p[0].Substring(p[0].IndexOf('.') + 1) : p[0];
                yield return new InstalledApp
                {
                    Id = "appx:" + p[1], Store = true, Package = p[1], Name = shown, Publisher = pub, Version = p[3], Folder = p[4],
                    Guard = StoreKeep.Contains(p[0], StringComparer.OrdinalIgnoreCase) || p[0].IndexOf("Extension", StringComparison.OrdinalIgnoreCase) >= 0 ? "Programs.Guard.Store" : null,
                };
            }
        }

        internal static readonly Regex Package = new Regex(@"^[A-Za-z0-9.\-_~]+$");
        internal static CommandResult PowerShell(ICommandRunner ps, string script) => ps.Run("powershell.exe", "-NoProfile -NonInteractive -Command \"" + script + "\"");
    }

    /// <summary>Finds what a program left behind. Only exact name matches, never a system folder or key.</summary>
    public static class Leftovers
    {
        // Folders and keys shared by many programs: never offered as a whole.
        static readonly HashSet<string> Never = new HashSet<string>(new[]
        {
            "microsoft", "windows", "windowsapps", "windowsnt", "commonfiles", "packagecache", "installer", "temp", "tmp", "packages", "programs",
            "desktop", "startmenu", "microsoftnet", "internetexplorer", "windowsdefender", "windowspowershell", "opticx", "opticxoptimizer",
            "nvidia", "nvidiacorporation", "intel", "amd", "realtek", "classes", "policies", "wow6432node", "clients", "registeredapplications",
            "odbc", "system", "users", "public", "default", "programdata", "programfiles", "programfilesx86", "appdata", "local", "locallow", "roaming",
            // The user's own, and where stores keep every game (Epic's do not show up as installed programs).
            "documents", "downloads", "pictures", "music", "videos", "savedgames", "onedrive", "games", "steamapps", "steamlibrary", "epicgames", "goggames", "eagames", "riotgames", "xboxgames",
        });

        static readonly string[] Hives = { @"HKCU\Software", @"HKLM\SOFTWARE", @"HKLM\SOFTWARE\WOW6432Node" };

        public static string Norm(string s) => new string((s ?? "").ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());

        /// <summary>The names a folder or key of this program may have, normalized.</summary>
        public static HashSet<string> Names(InstalledApp app)
        {
            var all = new HashSet<string>();
            void Add(string s) { var n = Norm(s); if (n.Length >= 3 && !Never.Contains(n)) all.Add(n); }
            Add(app.Name);
            Add(Regex.Replace(app.Name, @"\(.*?\)|\bv?\d+(\.\d+)+\b|\b(x64|x86|64-bit|32-bit|amd64|arm64)\b|\s-\s.*$", " ", RegexOptions.IgnoreCase));
            if (!string.IsNullOrEmpty(app.Folder)) Add(Path.GetFileName(app.Folder));
            return all;
        }

        public static string Publisher(InstalledApp app)
        {
            var p = app.Publisher ?? "";
            for (var i = 0; i < 3; i++) p = Regex.Replace(p, @"[,.]?\s*(Inc\.?|LLC|Ltd\.?|Limited|Corporation|Corp\.?|GmbH|S\.?A\.?|Co\.?|AG|B\.?V\.?|Software)\s*$", "", RegexOptions.IgnoreCase).Trim();
            var n = Norm(p);
            return n.Length >= 3 ? n : null;
        }

        static bool Under(string path, string folder) =>
            !string.IsNullOrEmpty(folder) && path.StartsWith(folder.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);

        /// <summary>A folder OpTicX may move to the Recycle Bin: inside a known place or two levels into a drive, never a system or shared one.</summary>
        public static bool SafeFolder(string path, AppRoots roots)
        {
            if (string.IsNullOrEmpty(path) || !Path.IsPathRooted(path) || path.Contains("..")) return false;
            path = path.TrimEnd('\\');
            if (Never.Contains(Norm(Path.GetFileName(path)))) return false;
            if (Under(path, roots.Windows) || string.Equals(path, roots.Windows, StringComparison.OrdinalIgnoreCase)) return false;
            // Never a known place itself or anything that holds one (the user's folder, a drive).
            if (roots.All.Concat(roots.Personal).Any(r => string.Equals(r.TrimEnd('\\'), path, StringComparison.OrdinalIgnoreCase) || Under(r, path))) return false;
            if (roots.All.Any(r => Under(path, r))) return true;
            return path.Substring(Path.GetPathRoot(path).Length).Split('\\').Length >= 2;
        }

        static bool SafeKey(string key)
        {
            var hive = Hives.Where(h => key.StartsWith(h + "\\", StringComparison.OrdinalIgnoreCase)).OrderByDescending(h => h.Length).FirstOrDefault();
            if (hive == null) return key.IndexOf(@"\CurrentVersion\Uninstall\", StringComparison.OrdinalIgnoreCase) > 0;
            return key.Substring(hive.Length + 1).Split('\\').All(p => p.Length > 0) && !Never.Contains(Norm(key.Substring(key.LastIndexOf('\\') + 1)));
        }

        public static IReadOnlyList<Leftover> Find(InstalledApp app, IRegistry reg, IAppFiles files, AppRoots roots)
        {
            var found = new List<Leftover>();
            // Where the other installed programs are: a folder that holds one (Steam with its games) stays.
            var others = InstalledApps.Keys.SelectMany(root => reg.GetSubKeyNames(root).Select(s => root + "\\" + s)).Where(k => !string.Equals(k, app.Id, StringComparison.OrdinalIgnoreCase))
                .Select(k => InstalledApps.Clean(reg.GetValue(k, "InstallLocation") as string)).Where(f => f != null).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            bool Mine(string f) => SafeFolder(f, roots) && !others.Any(o => Under(o, f) && files.FolderExists(o));
            void Folder(string f) { if (Mine(f) && files.FolderExists(f) && !found.Any(x => x.Kind == "folder" && (string.Equals(x.Path, f, StringComparison.OrdinalIgnoreCase) || Under(f, x.Path)))) { found.RemoveAll(x => x.Kind == "folder" && Under(x.Path, f)); found.Add(new Leftover { Kind = "folder", Path = f }); } }
            void Key(string k) { if (SafeKey(k) && !found.Any(x => x.Kind == "key" && (string.Equals(x.Path, k, StringComparison.OrdinalIgnoreCase) || Under(k, x.Path)))) found.Add(new Leftover { Kind = "key", Path = k }); }

            if (app.Store)
            {
                var p = app.Package.Split('_');
                if (p.Length >= 5) Folder(Path.Combine(roots.Packages, p[0] + "_" + p[p.Length - 1]));
                return found;
            }

            var names = Names(app);
            var pub = Publisher(app);
            if (!string.IsNullOrEmpty(app.Folder)) Folder(app.Folder);
            foreach (var root in roots.Named)
                foreach (var f in files.Folders(root))
                {
                    var n = Norm(Path.GetFileName(f));
                    if (names.Contains(n)) Folder(f);
                    else if (n == pub)
                    {
                        var inside = files.Folders(f);
                        var mine = inside.Where(i => names.Contains(Norm(Path.GetFileName(i)))).ToList();
                        // The maker's folder goes too only when nothing else of theirs is in it.
                        if (mine.Count > 0 && mine.Count == inside.Count && files.Files(f, "*", false).Count == 0) Folder(f);
                        else foreach (var m in mine) Folder(m);
                    }
                }

            // Shortcuts that open something in its folder.
            var homes = found.Where(x => x.Kind == "folder").Select(x => x.Path).ToList();
            if (homes.Count > 0)
                foreach (var root in new[] { roots.Desktop, roots.UserDesktop, roots.StartMenu, roots.UserStartMenu }.Where(r => !string.IsNullOrEmpty(r)))
                    foreach (var lnk in files.Files(root, "*.lnk", true))
                    {
                        if (homes.Any(h => Under(lnk, h))) continue;
                        var t = files.ShortcutTarget(lnk);
                        if (t != null && homes.Any(h => Under(t, h))) found.Add(new Leftover { Kind = "file", Path = lnk });
                    }

            foreach (var hive in Hives)
                foreach (var k in reg.GetSubKeyNames(hive))
                {
                    var n = Norm(k);
                    if (names.Contains(n)) Key(hive + "\\" + k);
                    else if (n == pub)
                    {
                        var inside = reg.GetSubKeyNames(hive + "\\" + k);
                        var mine = inside.Where(i => names.Contains(Norm(i))).ToList();
                        if (mine.Count > 0 && mine.Count == inside.Count && reg.GetValueNames(hive + "\\" + k).Count == 0) Key(hive + "\\" + k);
                        else foreach (var m in mine) Key(hive + "\\" + k + "\\" + m);
                    }
                }
            if (reg.GetValueNames(app.Id).Count > 0 || reg.GetSubKeyNames(app.Id).Count > 0) Key(app.Id);

            var places = new[] { app.Folder }.Concat(homes).Where(h => !string.IsNullOrEmpty(h) && Mine(h)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (places.Count == 0) return found;

            bool Inside(string text) => places.Any(h => (Environment.ExpandEnvironmentVariables(text ?? "")).Trim('"', ' ').StartsWith(h.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase));

            // What opens with Windows from its folder, and its short name for the Run box.
            foreach (var hive in Hives)
            {
                var run = hive + @"\Microsoft\Windows\CurrentVersion\Run";
                foreach (var v in reg.GetValueNames(run))
                    if (Inside(reg.GetValue(run, v) as string)) found.Add(new Leftover { Kind = "startup", Path = run + "\\" + v, Detail = run, Name = v, Label = v });
                var paths = hive + @"\Microsoft\Windows\CurrentVersion\App Paths";
                foreach (var k in reg.GetSubKeyNames(paths)) if (Inside(reg.GetValue(paths + "\\" + k, "") as string)) Key(paths + "\\" + k);
            }

            // Its permissions in the firewall.
            const string firewall = @"HKLM\SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\FirewallRules";
            foreach (var v in reg.GetValueNames(firewall))
            {
                var rule = (reg.GetValue(firewall, v) as string ?? "").Split('|');
                var app_ = rule.FirstOrDefault(p => p.StartsWith("App=", StringComparison.OrdinalIgnoreCase));
                if (app_ == null || !Inside(app_.Substring(4))) continue;
                var title = rule.FirstOrDefault(p => p.StartsWith("Name=", StringComparison.OrdinalIgnoreCase))?.Substring(5);
                found.Add(new Leftover { Kind = "firewall", Path = firewall + "\\" + v, Detail = firewall, Name = v, Label = (string.IsNullOrEmpty(title) || title[0] == '@' ? "" : title + " · ") + app_.Substring(4) });
            }

            // Services whose program lives in its folder. Never one Windows starts while booting.
            const string services = @"HKLM\SYSTEM\CurrentControlSet\Services";
            foreach (var s in reg.GetSubKeyNames(services))
            {
                var image = (reg.GetValue(services + "\\" + s, "ImagePath") as string ?? "").Trim('"');
                if (image.Length > 0 && places.Any(h => image.IndexOf(h.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase) >= 0)
                    && !(reg.GetValue(services + "\\" + s, "Start") is int st && st == 0)) found.Add(new Leftover { Kind = "service", Path = s });
            }

            // Scheduled tasks that run something in its folder.
            if (!string.IsNullOrEmpty(roots.Tasks))
                foreach (var file in files.Files(roots.Tasks, "*", true))
                {
                    var xml = files.ReadText(file) ?? "";
                    foreach (Match m in Regex.Matches(xml, @"<Command>(.*?)</Command>", RegexOptions.Singleline))
                        if (places.Any(h => Environment.ExpandEnvironmentVariables(m.Groups[1].Value.Trim().Trim('"')).StartsWith(h.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)))
                        { found.Add(new Leftover { Kind = "task", Path = file.Substring(roots.Tasks.TrimEnd('\\').Length), Detail = file }); break; }
                }
            return found;
        }
    }

    public class RemoveResult { public int Removed, AtRestart; public List<string> Failed = new List<string>(); public string Backup; }

    /// <summary>Runs a program's own uninstaller and removes what it left. Registry keys, services and tasks are saved first; folders and files go to the Recycle Bin.</summary>
    public class Uninstaller
    {
        readonly IRegistry reg;
        readonly ICommandRunner commands, slow;
        readonly IAppFiles files;
        readonly string backupRoot;
        public AppRoots Roots { get; }

        public static readonly string DefaultBackupRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "OpTicXoptimizer", "uninstall");

        public Uninstaller(IRegistry reg, ICommandRunner commands, ICommandRunner slow, IAppFiles files, AppRoots roots, string backupRoot)
        { this.reg = reg; this.commands = commands; this.slow = slow; this.files = files; Roots = roots; this.backupRoot = backupRoot; }

        public IReadOnlyList<InstalledApp> List() => InstalledApps.List(reg, files, commands);
        public IReadOnlyList<Leftover> Leftovers(InstalledApp app) => Tools.Leftovers.Find(app, reg, files, Roots);
        /// <summary>Windows still lists it: the uninstaller failed, was cancelled, or is still open.</summary>
        public bool StillListed(InstalledApp app) => app.Store ? InstalledApps.Store(commands).Any(a => a.Package == app.Package) : reg.GetValueNames(app.Id).Count > 0;

        /// <summary>exe and arguments of its uninstaller; null when it has none or the file is gone.</summary>
        public (string Exe, string Args)? Command(InstalledApp app)
        {
            var u = (app.Uninstall ?? "").Trim();
            if (u.Length == 0) return null;
            var msi = Regex.Match(u, @"^\S*msiexec(\.exe)?\s.*?(\{[0-9A-Fa-f\-]{36}\})", RegexOptions.IgnoreCase);
            if (msi.Success) return ("msiexec.exe", "/x " + msi.Groups[2].Value); // /I in the entry would open "repair"; /x removes
            string exe, args;
            if (u.StartsWith("\"")) { var end = u.IndexOf('"', 1); if (end < 0) return null; exe = u.Substring(1, end - 1); args = u.Substring(end + 1).Trim(); }
            else { var end = u.IndexOf(".exe", StringComparison.OrdinalIgnoreCase); if (end < 0) return null; exe = u.Substring(0, end + 4); args = u.Substring(end + 4).Trim(); }
            exe = Environment.ExpandEnvironmentVariables(exe);
            return Path.IsPathRooted(exe) && files.FileExists(exe) ? (exe, args) : ((string, string)?)null;
        }

        /// <summary>Runs its own uninstaller and waits. Returns null when it ended well, or what went wrong.</summary>
        public string RunUninstaller(InstalledApp app)
        {
            if (app.Guard != null) throw new InvalidOperationException(app.Guard);
            if (app.Store)
            {
                if (!InstalledApps.Package.IsMatch(app.Package)) return "package";
                var r = InstalledApps.PowerShell(slow, "Remove-AppxPackage -Package '" + app.Package + "'");
                return r.ExitCode == 0 ? null : "code " + r.ExitCode;
            }
            var c = Command(app);
            if (c == null) return "missing";
            var code = slow.Run(c.Value.Exe, c.Value.Args).ExitCode;
            return code == 0 || code == 3010 || code == 1641 ? null : "code " + code; // 3010/1641: done, Windows wants a restart
        }

        /// <summary>Removes the leftovers chosen. Anything that cannot be saved first is left in place.</summary>
        public RemoveResult Remove(InstalledApp app, IEnumerable<Leftover> chosen, DateTime now)
        {
            if (app.Guard != null) throw new InvalidOperationException(app.Guard);
            var res = new RemoveResult { Backup = Path.Combine(backupRoot, now.ToString("yyyyMMdd-HHmmss") + "-" + Safe(app.Name)) };
            var made = false;
            var n = 0;
            var exported = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string Save(string ext) { if (!made) { files.CreateFolder(res.Backup); made = true; } return Path.Combine(res.Backup, (++n).ToString("00") + ext); }
            bool Export(string key) { var to = Save(".reg"); return commands.Run("reg.exe", "export \"" + key + "\" \"" + to + "\" /y /reg:64").ExitCode == 0; }

            // Services first, so their files are free; keys last, the uninstall entry among them.
            foreach (var l in chosen.OrderBy(x => x.Kind == "service" ? 0 : x.Kind == "task" ? 1 : x.Kind == "key" || x.Name != null ? 3 : 2).ToList())
            {
                bool ok = false, later = false;
                try
                {
                    switch (l.Kind)
                    {
                        case "service":
                            if (!Regex.IsMatch(l.Path, @"^[\w.\-]+$") || !Export(@"HKLM\SYSTEM\CurrentControlSet\Services\" + l.Path)) break;
                            commands.Run("sc.exe", "stop \"" + l.Path + "\"");
                            ok = commands.Run("sc.exe", "delete \"" + l.Path + "\"").ExitCode == 0;
                            break;
                        case "task":
                            if (l.Path.Contains("\"") || !Under(l.Detail, Roots.Tasks)) break;
                            files.Copy(l.Detail, Save(".xml"));
                            ok = commands.Run("schtasks.exe", "/delete /tn \"" + l.Path + "\" /f").ExitCode == 0;
                            break;
                        case "key":
                            if (l.Path.Contains("\"") || !Export(l.Path)) break;
                            reg.DeleteKey(l.Path);
                            ok = reg.GetValueNames(l.Path).Count == 0 && reg.GetSubKeyNames(l.Path).Count == 0;
                            break;
                        case "folder":
                            if (!Tools.Leftovers.SafeFolder(l.Path, Roots)) break;
                            files.CloseInside(l.Path);
                            ok = files.Recycle(l.Path) || (later = files.DeleteAtRestart(l.Path));
                            break;
                        case "startup": case "firewall":
                            if (!ValueKeys.IsMatch(l.Detail) || !exported.Contains(l.Detail) && !Export(l.Detail)) break;
                            exported.Add(l.Detail);
                            reg.DeleteValue(l.Detail, l.Name);
                            ok = !reg.GetValueNames(l.Detail).Contains(l.Name, StringComparer.OrdinalIgnoreCase);
                            break;
                        case "file":
                            ok = l.Path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) && files.Recycle(l.Path);
                            break;
                    }
                }
                catch (Exception) { ok = false; }
                if (later) res.AtRestart++; else if (ok) res.Removed++; else res.Failed.Add(l.Shown);
            }
            if (!made) res.Backup = null;
            return res;
        }

        // The only two places where single values are removed.
        static readonly Regex ValueKeys = new Regex(@"^HK(LM|CU)\\Software\\(WOW6432Node\\)?Microsoft\\Windows\\CurrentVersion\\Run$|^HKLM\\SYSTEM\\CurrentControlSet\\Services\\SharedAccess\\Parameters\\FirewallPolicy\\FirewallRules$", RegexOptions.IgnoreCase);

        static bool Under(string path, string folder) => !string.IsNullOrEmpty(path) && !string.IsNullOrEmpty(folder) && path.StartsWith(folder.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
        static string Safe(string name) { var s = new string((name ?? "").Where(ch => char.IsLetterOrDigit(ch) || ch == '-' || ch == ' ').ToArray()).Trim(); return s.Length == 0 ? "app" : s.Length > 40 ? s.Substring(0, 40) : s; }
    }
}
