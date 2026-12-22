using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Tests.Fakes;
using OpTicX.Engine.Tools;
using Xunit;

namespace OpTicX.Engine.Tests;

public class UninstallerTests
{
    public class FakeFiles : IAppFiles
    {
        public readonly HashSet<string> Dirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, string> Text = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); // file -> content (shortcut: its target)
        public readonly List<string> Recycled = new List<string>(), Copied = new List<string>(), Closed = new List<string>(), Later = new List<string>();
        public string InUse; // a folder that will not go
        public void CloseInside(string p) => Closed.Add(p);
        public bool DeleteAtRestart(string p) { Later.Add(p); return true; }
        public bool FolderExists(string p) => Dirs.Contains(p);
        public bool FileExists(string p) => Text.ContainsKey(p);
        public IReadOnlyList<string> Folders(string p) => Dirs.Where(d => string.Equals(Path.GetDirectoryName(d), p, StringComparison.OrdinalIgnoreCase)).ToList();
        public IReadOnlyList<string> Files(string p, string pattern, bool deep) => Text.Keys.Where(f => (deep ? f.StartsWith(p + "\\", StringComparison.OrdinalIgnoreCase) : string.Equals(Path.GetDirectoryName(f), p, StringComparison.OrdinalIgnoreCase))
            && (pattern == "*" || f.EndsWith(pattern.Substring(1), StringComparison.OrdinalIgnoreCase))).ToList();
        public string ShortcutTarget(string lnk) => Text.TryGetValue(lnk, out var t) ? t : null;
        public string ReadText(string f) => Text.TryGetValue(f, out var t) ? t : null;
        public void CreateFolder(string p) => Dirs.Add(p);
        public void Copy(string f, string to) => Copied.Add(f + " > " + to);
        public bool Recycle(string p) { if (p == InUse) return false; Recycled.Add(p); Dirs.RemoveWhere(d => d.Equals(p, StringComparison.OrdinalIgnoreCase) || d.StartsWith(p + "\\", StringComparison.OrdinalIgnoreCase)); Text.Remove(p); return true; }
    }

    public class Runner : ICommandRunner
    {
        public readonly List<string> Ran = new List<string>(); public int Code; public string Output = "";
        public CommandResult Run(string exe, string args) { Ran.Add(exe + " " + args); return new CommandResult { ExitCode = Code, Output = Output }; }
    }

    public static readonly AppRoots Roots = new AppRoots
    {
        ProgramFiles = @"C:\PF", ProgramFilesX86 = @"C:\PF86", ProgramData = @"C:\PD", Roaming = @"C:\U\me\AppData\Roaming", Local = @"C:\U\me\AppData\Local",
        LocalLow = @"C:\U\me\AppData\LocalLow", StartMenu = @"C:\PD\SM", UserStartMenu = @"C:\U\me\AppData\Roaming\SM", Desktop = @"C:\U\Public\Desktop",
        UserDesktop = @"C:\U\me\Desktop", Tasks = @"C:\W\System32\Tasks", Windows = @"C:\W", Packages = @"C:\U\me\AppData\Local\Packages",
        Personal = new[] { @"C:\U\me\Mis cosas", @"C:\U\me\Descargas" },
    };

    const string Entry = @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Zap";
    readonly FakeRegistry reg = new FakeRegistry();
    readonly FakeFiles files = new FakeFiles();
    readonly Runner run = new Runner(), slow = new Runner();

    Uninstaller Make() => new Uninstaller(reg, run, slow, files, Roots, @"C:\PD\OpTicXoptimizer\uninstall");

    void Put(string key, string name, object value) => reg.SetValue(key, name, value, value is int ? RegistryValueKind.DWord : RegistryValueKind.String);

    void ZapInstalled()
    {
        Put(Entry, "DisplayName", "Zap Player 2.4.1 (x64)"); Put(Entry, "Publisher", "Zap Software Inc."); Put(Entry, "DisplayVersion", "2.4.1");
        Put(Entry, "InstallLocation", @"C:\PF\Zap Player\"); Put(Entry, "UninstallString", "\"C:\\PF\\Zap Player\\unins000.exe\" /x"); Put(Entry, "EstimatedSize", 2048); Put(Entry, "InstallDate", "20261201");
        files.Text[@"C:\PF\Zap Player\unins000.exe"] = "";
        foreach (var d in new[] { @"C:\PF\Zap Player", @"C:\U\me\AppData\Roaming\ZapPlayer", @"C:\PD\Zap", @"C:\PD\Zap\Zap Player", @"C:\U\me\AppData\Local\Zapper", @"C:\U\me\AppData\Local\Microsoft", @"C:\PD\SM\Zap Player" })
            files.Dirs.Add(d);
        files.Text[@"C:\U\me\Desktop\Zap.lnk"] = @"C:\PF\Zap Player\zap.exe";
        files.Text[@"C:\U\me\Desktop\Other.lnk"] = @"C:\PF\Other\o.exe";
        files.Text[@"C:\W\System32\Tasks\Zap Update"] = "<Task><Actions><Exec><Command>\"C:\\PF\\Zap Player\\update.exe\"</Command></Exec></Actions></Task>";
        files.Text[@"C:\W\System32\Tasks\Defrag"] = "<Command>%windir%\\system32\\defrag.exe</Command>";
        Put(@"HKCU\Software\Zap Player", "x", 1); Put(@"HKLM\SOFTWARE\Zap\Zap Player", "x", 1); Put(@"HKLM\SOFTWARE\Microsoft\Zap", "x", 1); Put(@"HKLM\SOFTWARE\Zapper", "x", 1);
        Put(@"HKLM\SYSTEM\CurrentControlSet\Services\ZapSvc", "ImagePath", "\"C:\\PF\\Zap Player\\svc.exe\"");
        Put(@"HKLM\SYSTEM\CurrentControlSet\Services\ZapBoot", "ImagePath", @"C:\PF\Zap Player\boot.sys"); Put(@"HKLM\SYSTEM\CurrentControlSet\Services\ZapBoot", "Start", 0);
        Put(@"HKLM\SYSTEM\CurrentControlSet\Services\Audio", "ImagePath", @"C:\W\System32\svchost.exe");
    }

    [Fact]
    public void List_ReadsEntries_SkipsUpdatesAndHidden_AndGuardsSharedPieces()
    {
        ZapInstalled();
        Put(Entry + "KB", "DisplayName", "Update for Zap"); Put(Entry + "KB", "ParentKeyName", "Zap");
        Put(Entry + "Sys", "DisplayName", "Hidden"); Put(Entry + "Sys", "SystemComponent", 1);
        Put(Entry + "Vc", "DisplayName", "Microsoft Visual C++ 2015-2022 Redistributable (x64)"); Put(Entry + "Vc", "UninstallString", "x.exe");
        Put(Entry + "Nv", "DisplayName", "NVIDIA Graphics Driver 566.36"); Put(Entry + "Nv", "Publisher", "NVIDIA Corporation"); Put(Entry + "Nv", "UninstallString", "x.exe");
        Put(@"HKLM\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Zap", "DisplayName", "Zap Player 2.4.1 (x64)"); Put(@"HKLM\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Zap", "DisplayVersion", "2.4.1");
        run.Output = "SpotifyAB.SpotifyMusic|SpotifyAB.SpotifyMusic_1.2.3.0_x64__zpdnekdrzrea0|CN=Spotify AB, O=x|1.2.3.0|C:\\WA\\s\n"
            + "Microsoft.WindowsStore|Microsoft.WindowsStore_1_x64__8wekyb3d8bbwe|CN=Microsoft Corporation|1|C:\\WA\\w\nbad|na me|x|1|y\n";

        var apps = Make().List();

        Assert.Equal(new[] { "Microsoft Visual C++ 2015-2022 Redistributable (x64)", "NVIDIA Graphics Driver 566.36", "SpotifyMusic", "WindowsStore", "Zap Player 2.4.1 (x64)" }, apps.Select(a => a.Name));
        var zap = apps.Last();
        Assert.Equal(@"C:\PF\Zap Player", zap.Folder); Assert.Equal(2048L * 1024, zap.Bytes); Assert.Equal(new DateTime(2026, 12, 1), zap.Date); Assert.Null(zap.Guard);
        Assert.Equal("Programs.Guard.Shared", apps[0].Guard); Assert.Equal("Programs.Guard.Driver", apps[1].Guard);
        Assert.Null(apps[2].Guard); Assert.Equal("Spotify AB", apps[2].Publisher); Assert.Equal("Programs.Guard.Store", apps[3].Guard);
    }

    [Fact]
    public void Leftovers_OnlyExactNames_NeverSystemPlaces_NorBootServices()
    {
        ZapInstalled();
        var u = Make(); var app = u.List().Single(a => a.Name.StartsWith("Zap"));
        reg.DeleteKey(Entry); // its uninstaller ran

        var found = u.Leftovers(app).Select(l => l.Kind + " " + l.Path).ToList();

        Assert.Equal(new[]
        {
            @"folder C:\PF\Zap Player", @"folder C:\PD\Zap", @"folder C:\U\me\AppData\Roaming\ZapPlayer", @"folder C:\PD\SM\Zap Player", @"file C:\U\me\Desktop\Zap.lnk",
            @"key HKCU\Software\Zap Player", @"key HKLM\SOFTWARE\Zap", @"service ZapSvc", @"task \Zap Update",
        }, found);
    }

    // Uninstalling Steam must not offer the folder with every game in it, nor what belongs to those games.
    [Fact]
    public void Leftovers_AFolderWithAnotherProgramInside_Stays()
    {
        ZapInstalled();
        Put(Entry + "Game", "DisplayName", "Some Game"); Put(Entry + "Game", "InstallLocation", @"C:\PF\Zap Player\games\some");
        files.Dirs.Add(@"C:\PF\Zap Player\games\some");
        var u = Make(); var app = u.List().Single(a => a.Name.StartsWith("Zap"));

        var found = u.Leftovers(app).Select(l => l.Kind + " " + l.Path).ToList();
        Assert.DoesNotContain(@"folder C:\PF\Zap Player", found);
        Assert.DoesNotContain("service ZapSvc", found);
        Assert.Contains(@"folder C:\U\me\AppData\Roaming\ZapPlayer", found);

        files.Dirs.Remove(@"C:\PF\Zap Player\games\some"); // its entry stayed but the game is gone
        Assert.Contains(@"folder C:\PF\Zap Player", u.Leftovers(app).Select(l => l.Kind + " " + l.Path));
    }

    [Fact]
    public void Folder_ABinFolderMeansTheOneAbove()
    {
        Put(Entry, "DisplayName", "Android Studio"); Put(Entry, "DisplayIcon", @"C:\PF\Android\Android Studio\bin\studio64.exe,0"); Put(Entry, "UninstallString", "u.exe");
        Assert.Equal(@"C:\PF\Android\Android Studio", InstalledApps.Read(reg, files, Entry).Folder);
    }

    [Theory]
    [InlineData(@"C:\PF", false)] [InlineData(@"C:\U\me", false)] [InlineData(@"C:\W\Zap", false)] [InlineData(@"D:\Zap", false)] [InlineData(@"C:\PF\Microsoft", false)]
    [InlineData(@"C:\PF\..\W", false)] [InlineData(@"C:\", false)] [InlineData(@"C:\U\me\Mis cosas", false)] [InlineData(@"C:\U\me\Descargas\", false)] [InlineData(@"D:\Mis\Downloads", false)] [InlineData(@"C:\PF\Epic Games", false)] [InlineData(@"C:\U\me\Descargas\Zap", true)] [InlineData(@"D:\Games\Zap", true)] [InlineData(@"C:\PF\Common Files\Zap", true)]
    public void SafeFolder_NeverAKnownPlaceOrWhatHoldsOne(string path, bool safe) => Assert.Equal(safe, Leftovers.SafeFolder(path, Roots));

    [Fact]
    public void Uninstall_RunsItsOwnUninstaller_MsiWithRemoveNotRepair()
    {
        ZapInstalled();
        var u = Make(); var zap = u.List().Single(a => a.Name.StartsWith("Zap"));
        Assert.Null(u.RunUninstaller(zap));
        Assert.Equal("C:\\PF\\Zap Player\\unins000.exe /x", slow.Ran.Single());

        var msi = new InstalledApp { Name = "M", Uninstall = "MsiExec.exe /I{12345678-1234-1234-1234-123456789ABC}" };
        Assert.Equal(("msiexec.exe", "/x {12345678-1234-1234-1234-123456789ABC}"), u.Command(msi));
        Assert.Null(u.Command(new InstalledApp { Uninstall = @"C:\Gone\uninst.exe /S" }));
        slow.Code = 1602; Assert.Equal("code 1602", u.RunUninstaller(zap));
        Assert.Throws<InvalidOperationException>(() => u.RunUninstaller(new InstalledApp { Guard = "Programs.Guard.Shared" }));
    }

    [Fact]
    public void Remove_SavesKeysServicesAndTasksFirst_FoldersToTheRecycleBin()
    {
        ZapInstalled();
        var u = Make(); var app = u.List().Single(a => a.Name.StartsWith("Zap"));
        var left = u.Leftovers(app); // forced: its entry is still there and is offered too
        Assert.Contains(left, l => l.Path == Entry);
        run.Ran.Clear();

        var res = u.Remove(app, left, new DateTime(2026, 12, 15, 10, 0, 0));

        Assert.Empty(res.Failed); Assert.Equal(left.Count, res.Removed);
        Assert.Equal(@"C:\PD\OpTicXoptimizer\uninstall\20261215-100000-Zap Player 241 x64", res.Backup);
        Assert.StartsWith(@"reg.exe export ""HKLM\SYSTEM\CurrentControlSet\Services\ZapSvc""", run.Ran[0]);
        Assert.Contains("sc.exe delete \"ZapSvc\"", run.Ran);
        Assert.Contains("schtasks.exe /delete /tn \"\\Zap Update\" /f", run.Ran);
        Assert.Single(files.Copied);
        Assert.Empty(reg.GetValueNames(Entry)); Assert.Empty(reg.GetValueNames(@"HKCU\Software\Zap Player"));
        Assert.Contains(@"C:\PF\Zap Player", files.Recycled); Assert.Contains(@"C:\U\me\Desktop\Zap.lnk", files.Recycled);
        Assert.Contains(@"C:\U\me\AppData\Local\Microsoft", files.Dirs);
    }

    [Fact]
    public void Remove_ClosesIt_TakesStartupAndFirewall_AndLeavesWhatIsInUseForTheRestart()
    {
        ZapInstalled();
        const string run_ = @"HKCU\Software\Microsoft\Windows\CurrentVersion\Run", wall = @"HKLM\SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\FirewallRules", paths = @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths";
        Put(run_, "Zap", "\"C:\\PF\\Zap Player\\zap.exe\" -tray"); Put(run_, "Other", @"C:\PF\Other\o.exe"); Put(run_, "Near", @"C:\PF\Zap Player 2\z.exe");
        Put(wall, "{1}", @"v2.33|Action=Allow|App=C:\PF\Zap Player\zap.exe|Name=Zap|"); Put(wall, "{2}", @"v2.33|Action=Allow|App=C:\PF\Other\o.exe|Name=Other|");
        Put(paths + @"\zap.exe", "", @"C:\PF\Zap Player\zap.exe"); Put(paths + @"\o.exe", "", @"C:\PF\Other\o.exe");
        var u = Make(); var app = u.List().Single(a => a.Name.StartsWith("Zap"));
        var left = u.Leftovers(app); files.InUse = @"C:\PF\Zap Player";
        Assert.Equal("Zap", left.Single(l => l.Kind == "startup").Shown); Assert.Equal(@"Zap · C:\PF\Zap Player\zap.exe", left.Single(l => l.Kind == "firewall").Shown);

        var res = u.Remove(app, left, DateTime.Now);

        Assert.Empty(res.Failed); Assert.Equal(1, res.AtRestart); Assert.Equal(files.InUse, files.Later.Single()); Assert.Contains(files.InUse, files.Closed);
        Assert.Equal(new[] { "Near", "Other" }, reg.GetValueNames(run_).OrderBy(x => x)); Assert.Equal("{2}", reg.GetValueNames(wall).Single()); Assert.Equal("o.exe", reg.GetSubKeyNames(paths).Single());
        Assert.Contains(run.Ran, r => r.StartsWith("reg.exe export \"" + wall)); // saved before
        // Never a value anywhere else, whatever the list says.
        Put(@"HKLM\SOFTWARE\Zapper", "keep", 1);
        Assert.Equal(1, u.Remove(app, new[] { new Leftover { Kind = "startup", Path = "x", Detail = @"HKLM\SOFTWARE\Zapper", Name = "keep" } }, DateTime.Now).Failed.Count); Assert.Contains("keep", reg.GetValueNames(@"HKLM\SOFTWARE\Zapper"));
    }

    // On real files, in a folder of its own: only what is running from it is closed, and it can then go.
    [Fact]
    public void CloseInside_EndsOnlyWhatRunsFromThatFolder()
    {
        var dir = Path.Combine(Path.GetTempPath(), "opticx-close-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
        var exe = Path.Combine(dir, "zapwait.exe"); File.Copy(Path.Combine(Environment.SystemDirectory, "PING.EXE"), exe);
        System.Diagnostics.Process Start(string f) => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(f, "-n 60 127.0.0.1") { UseShellExecute = false, CreateNoWindow = true });
        using (var mine = Start(exe)) using (var other = Start(Path.Combine(Environment.SystemDirectory, "PING.EXE")))
            try { new WindowsAppFiles().CloseInside(dir); Assert.True(mine.WaitForExit(5000)); Assert.False(other.HasExited); }
            finally { foreach (var p in new[] { mine, other }) try { if (!p.HasExited) p.Kill(); } catch (InvalidOperationException) { } }
        for (var i = 0; i < 20 && Directory.Exists(dir); i++) try { Directory.Delete(dir, true); } catch (Exception) { System.Threading.Thread.Sleep(100); }
        Assert.False(Directory.Exists(dir));
    }

    [Fact]
    public void Remove_AKeyThatCannotBeSaved_StaysInPlace()
    {
        ZapInstalled();
        var u = Make(); var app = u.List().Single(a => a.Name.StartsWith("Zap"));
        run.Code = 1;
        var res = u.Remove(app, new[] { new Leftover { Kind = "key", Path = @"HKCU\Software\Zap Player" }, new Leftover { Kind = "folder", Path = @"C:\W" } }, DateTime.Now);
        Assert.Equal(0, res.Removed); Assert.Equal(2, res.Failed.Count);
        Assert.NotEmpty(reg.GetValueNames(@"HKCU\Software\Zap Player")); Assert.Empty(files.Recycled);
    }

    [Fact]
    public void StoreApp_RemovedWithPowerShell_LeftoverIsItsPackageFolder()
    {
        var u = Make();
        var app = new InstalledApp { Store = true, Name = "SpotifyMusic", Package = "SpotifyAB.SpotifyMusic_1.2.3.0_x64__zpdnekdrzrea0" };
        files.Dirs.Add(@"C:\U\me\AppData\Local\Packages\SpotifyAB.SpotifyMusic_zpdnekdrzrea0");
        Assert.Null(u.RunUninstaller(app));
        Assert.Contains("Remove-AppxPackage -Package 'SpotifyAB.SpotifyMusic_1.2.3.0_x64__zpdnekdrzrea0'", slow.Ran.Single());
        Assert.Equal(@"C:\U\me\AppData\Local\Packages\SpotifyAB.SpotifyMusic_zpdnekdrzrea0", u.Leftovers(app).Single().Path);
        Assert.Equal("package", u.RunUninstaller(new InstalledApp { Store = true, Package = "x'; rm" }));
    }
}
