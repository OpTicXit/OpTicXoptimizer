using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;
using OpTicX.Engine.Backup;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Engine;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Tools;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

public class ToolsTests : IDisposable
{
    class Runner : ICommandRunner
    {
        public readonly List<string> Ran = new List<string>(); public Func<string, int> Code = _ => 0;
        public CommandResult Run(string exe, string args) { Ran.Add(exe + " " + args); return new CommandResult { ExitCode = Code(exe + " " + args), Output = "" }; }
    }

    readonly string dir = Path.Combine(Path.GetTempPath(), "opticx-tools-" + Guid.NewGuid().ToString("N"));
    readonly FakeRegistry reg = new FakeRegistry();
    readonly Runner run = new Runner();
    const string Svc = @"HKLM\SYSTEM\CurrentControlSet\Services\";

    public ToolsTests() => Directory.CreateDirectory(dir);
    public void Dispose() => Directory.Delete(dir, true);

    string File_(string path, int size = 10)
    {
        var p = Path.Combine(dir, path); Directory.CreateDirectory(Path.GetDirectoryName(p)); File.WriteAllBytes(p, new byte[size]); File.SetLastWriteTimeUtc(p, DateTime.UtcNow.AddDays(-5)); return p;
    }

    static string CatalogDir
    {
        get { var d = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory); while (!File.Exists(Path.Combine(d.FullName, "OpTicX.sln")) && !Directory.Exists(Path.Combine(d.FullName, "catalog-notes"))) d = d.Parent; return Path.Combine(d.FullName, "catalog"); }
    }

    // ---- services
        [Theory]
        [InlineData(" NOEXECUTE=OPTIN  TESTSIGNING  HYPERVISORLAUNCHTYPE=AUTO", true)]
        [InlineData(" NOEXECUTE=OPTIN  NOVGA", false)]
        [InlineData(null, false)]
        public void TestMode_IsReadFromTheStartOptions(string options, bool on)
        {
            var reg = new FakeRegistry();
            if (options != null) reg.Values[FakeRegistry.K(@"HKLM\SYSTEM\CurrentControlSet\Control", "SystemStartOptions")] = options;
            Assert.Equal(on, OpTicX.Engine.Tools.TestMode.On(reg));
        }

    [Fact]
    public void Winget_OnlyFromTheProtectedFolder()
    {
        const string k = @"HKCU\Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages\";
        var reg = new FakeRegistry();
        Assert.Null(Winget.FindExe(reg, _ => true));
        foreach (var bad in new[] { @"Evil.App_1.0_x64__aaaa", @"Microsoft.DesktopAppInstaller_1.0_x64__evil" }) reg.SetValue(k + bad, "PackageRootFolder", @"C:\evil", Microsoft.Win32.RegistryValueKind.String);
        Assert.Null(Winget.FindExe(reg, _ => true));
        reg.SetValue(k + "Microsoft.DesktopAppInstaller_1.30.319.0_x64__8wekyb3d8bbwe", "PackageRootFolder", @"C:\evil", Microsoft.Win32.RegistryValueKind.String);
        Assert.EndsWith(@"\WindowsApps\Microsoft.DesktopAppInstaller_1.30.319.0_x64__8wekyb3d8bbwe\winget.exe", Winget.FindExe(reg, _ => true));
        Assert.Null(Winget.FindExe(reg, _ => false));
    }

    [Fact]
    public void VitalServices_CannotBeChanged_EvenCallingTheEngineDirectly()
    {
        foreach (var name in ServiceRules.VitalNames.Concat(new[] { "rpcss", "CDPSvc_x" }.Take(1)))
        {
            reg.SetValue(Svc + name, "Start", 2, RegistryValueKind.DWord);
            Assert.Throws<InvalidOperationException>(() => new ServiceChange(new ServiceSpec { Name = name, Applied = "disabled" }, reg, run).Write("disabled"));
        }
        Assert.Throws<InvalidOperationException>(() => new ServiceChange(new ServiceSpec { Name = "WpnUserService_3f2a1" }, reg, run).Write("disabled")); // a per-user copy too
        Assert.Empty(run.Ran);
    }

    [Fact]
    public void ServiceSwitch_SavesTheOriginal_AndPutsItBack()
    {
        var engine = new TweakEngine(new BackupStore(Path.Combine(dir, "m"), Path.Combine(dir, "u")), _ => new List<IChange>(), _ => true, _ => { });
        reg.SetValue(Svc + "Fax", "Start", 3, RegistryValueKind.DWord);
        ServiceSwitch.Set(engine, reg, run, "Fax", "disabled");
        Assert.Equal("sc.exe config \"Fax\" start= disabled", run.Ran.Single());
        Assert.True(ServiceSwitch.CanUndo(engine, "Fax"));
        reg.SetValue(Svc + "Fax", "Start", 4, RegistryValueKind.DWord);
        Assert.True(ServiceSwitch.Undo(engine, reg, run, "Fax"));
        Assert.Equal("sc.exe config \"Fax\" start= demand", run.Ran.Last());
        Assert.False(ServiceSwitch.CanUndo(engine, "Fax"));
        Assert.Throws<InvalidOperationException>(() => ServiceSwitch.Set(engine, reg, run, "WinDefend", "disabled"));
        Assert.Throws<ArgumentException>(() => ServiceSwitch.Set(engine, reg, run, "x\" & calc", "disabled"));
        Assert.Throws<ArgumentException>(() => ServiceSwitch.Set(engine, reg, run, "Fax", "boot"));
    }

    [Fact]
    public void ServiceList_FoldsUserCopies_AndClassifies()
    {
        foreach (var n in new[] { "OneSyncSvc", "OneSyncSvc_3f2a1", "RpcSs", "NgcSvc", "Acme", "HotKeyX" }) reg.SetValue(Svc + n, "Start", 2, RegistryValueKind.DWord);
        var list = WindowsServices.Build(new[] { Tuple.Create("OneSyncSvc_3f2a1", "Sync Host_3f2a1", true), Tuple.Create("RpcSs", "RPC", true), Tuple.Create("NgcSvc", "Passport", false),
            Tuple.Create("Acme", "Acme Updater", false), Tuple.Create("HotKeyX", "ASUS Fan Service", false), Tuple.Create("Gone", "Gone", false) }, reg);
        Assert.Equal(5, list.Count);
        var sync = list.Single(s => s.Name == "OneSyncSvc"); Assert.True(sync.Running); Assert.Equal("Sync Host", sync.DisplayName);
        Assert.Equal(ServiceLevel.Vital, list.Single(s => s.Name == "RpcSs").Level);
        Assert.Equal(ServiceLevel.Delicate, list.Single(s => s.Name == "NgcSvc").Level);
        Assert.Equal(ServiceLevel.Delicate, list.Single(s => s.Name == "HotKeyX").Level);
        Assert.Equal(ServiceLevel.Unknown, list.Single(s => s.Name == "Acme").Level);
    }

    [Fact]
    public void Catalog_TouchesNoVitalService()
    {
        foreach (var f in Directory.GetFiles(CatalogDir, "*.yml", SearchOption.AllDirectories))
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(f), @"service: \{ name: ([^,\s}]+)"))
                Assert.False(ServiceRules.IsVital(m.Groups[1].Value), f + ": " + m.Groups[1].Value);
    }

    // ---- cleaner
    [Fact]
    public void Cleaner_NeverLeavesItsFolder_AndThePatternProtectsTheRest()
    {
        var keep = File_(@"outside\doc.txt"); var gone = File_(@"area\sub\a.tmp"); var nested = File_(@"area\sub\thumbcache_1.db");
        using (var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", "/c mklink /J \"" + Path.Combine(dir, @"area\link") + "\" \"" + Path.Combine(dir, "outside") + "\" & mklink /J \"" + Path.Combine(dir, "rootlink") + "\" \"" + Path.Combine(dir, "outside") + "\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })) p.WaitForExit();
        Assert.True(Directory.Exists(Path.Combine(dir, "rootlink")));
        Assert.Equal(0, Cleaner.Files("x", true, TimeSpan.Zero, "thumbcache_*.db", new[] { Path.Combine(dir, "area") }).Clean().Files);
        Assert.True(File.Exists(nested));
        Cleaner.Files("x", true, TimeSpan.Zero, null, new[] { Path.Combine(dir, "area"), Path.Combine(dir, "rootlink") }).Clean(); // a junction inside, and one as the folder itself
        Assert.True(File.Exists(keep)); Assert.False(File.Exists(gone));
        Directory.Delete(Path.Combine(dir, "rootlink"));
        if (Directory.Exists(Path.Combine(dir, @"area\link"))) Directory.Delete(Path.Combine(dir, @"area\link"));
    }

    [Fact]
    public void Cleaner_Areas_DefaultsAndNoPersonalFolders()
    {
        var a = Cleaner.DefaultAreas(run, reg);
        Assert.Equal(new[] { "temp", "reports", "thumbnails", "updates" }, a.Where(x => x.OnByDefault).Select(x => x.Id));
        Assert.Equal(new[] { "apps", "recycle", "shaders", "windows-old" }, a.Where(x => !x.OnByDefault).Select(x => x.Id));
        reg.SetValue(@"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired", "x", 1, RegistryValueKind.DWord);
        Assert.Equal("Clean.Blocked.Restart", a.Single(x => x.Id == "updates").Blocked());
    }

    // ---- repairs
    [Fact]
    public void Repairs_RunEveryStep_AndReportFailures()
    {
        var all = Repairs.All(run, run, reg);
        Assert.Equal(all.Count, all.Select(r => r.Id).Distinct().Count());
        run.Code = c => c.StartsWith("ipconfig") ? 5 : 0;
        var r1 = Repairs.Run(all.Single(r => r.Id == "network"), null);
        Assert.False(r1.Ok); Assert.Contains("ipconfig.exe: 5", r1.Errors); Assert.Equal(5, run.Ran.Count);
        Assert.DoesNotContain(run.Ran, c => c.Contains("wlan delete")); // saved Wi-Fi networks stay
        run.Ran.Clear(); Assert.True(Repairs.Run(all.Single(r => r.Id == "disk-check"), null).Ok);
        Assert.DoesNotContain("/f", run.Ran.Single().ToLowerInvariant()); // reads only
    }

    [Fact]
    public void Repair_AThrowingStep_DoesNotStopTheRest()
    {
        var second = false;
        var r = Repairs.Run(new Repair { Id = "x", Steps = { new RepairStep { Text = "a", Run = () => throw new TimeoutException("t") }, new RepairStep { Text = "b", Run = () => { second = true; return null; } } } }, null);
        Assert.True(second); Assert.False(r.Ok);
    }

    // ---- winget
    [Fact]
    public void Programs_FileIsValid()
    {
        var l = ProgramList.Load(Path.Combine(Path.GetDirectoryName(CatalogDir), "catalog-notes", "programs.yml"));
        Assert.Equal(41, l.Items.Count); Assert.Equal(new[] { "AMD.Software", "AMD.RyzenMaster", "Intel.PerformancePackage", "Intel.ApplicationOptimization" }, l.Items.Where(i => i.Link).Select(i => i.Id));
        Assert.Equal(l.Items.Count, l.Items.Select(i => i.Id).Distinct().Count());
        Assert.All(l.Items, i => Assert.False(string.IsNullOrEmpty(i.What.Es) || string.IsNullOrEmpty(i.What.En)));
    }

    [Fact]
    public void Winget_TellsBattleNetWhereToGo()
    {
        new Winget(run, "winget.exe").Install("Blizzard.BattleNet"); Assert.Contains("Battle.net\" --exact", run.Ran.Single());
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(unchecked((int)0x8A15002B), null)]
    [InlineData(unchecked((int)0x8A150011), "hash")]
    [InlineData(5, "0x00000005")]
    public void Winget_MapsItsCodes(int code, string expected)
    {
        run.Code = _ => code;
        Assert.Equal(expected, new Winget(run, "winget.exe").Install("7zip.7zip"));
        Assert.DoesNotContain("ignore-security-hash", run.Ran.Single());
    }

    [Fact]
    public void Winget_RefusesBadIds_AndWorksWithoutIt()
    {
        Assert.Throws<ArgumentException>(() => new Winget(run, "winget.exe").Install("a b & calc"));
        Assert.Equal("missing", new Winget(run, null).Install("7zip.7zip")); Assert.Empty(new Winget(run, null).Installed());
    }

    // ---- reports
    [Fact]
    public void Privacy_RemovesPersonalData_AndKeepsTheRest()
    {
        var t = Privacy.Clean("2026-12-12 10:20:30 | C:\\Users\\Pepe Lopez\\AppData\\x.txt | PEPE on PC-DE-PEPE | 192.168.1.20 fe80::1c2d:3e4f:5a6b:7c8d | 00-1A-2B-3C-4D-5E | p.l+x@mail.com | S-1-5-21-1-2-3-1001 | device:USB\\VID_1&PID_2\\5&2a7b&0&1:Enable", "Pepe", "PC-DE-PEPE");
        foreach (var bad in new[] { "Pepe", "PEPE", "Lopez", "192.168", "fe80", "1A-2B", "mail.com", "1-2-3", "2a7b" }) Assert.DoesNotContain(bad, t);
        Assert.StartsWith("2026-12-12 10:20:30 | ", t); Assert.Contains("AppData\\x.txt", t); Assert.Contains("VID_1&PID_2", t);
        Assert.Contains("26.2.1", Privacy.Clean("version 26.2.1", "u", "m"));
    }
}
