using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using OpTicX.App.Infrastructure;
using OpTicX.App.ViewModels;
using OpTicX.Engine.Engine;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Tests.Fakes;
using OpTicX.Engine.Tools;
using Xunit;

public class FirstBootViewModelTests
{
    readonly FakeCommandRunner winget = new FakeCommandRunner();
    readonly List<string> applied = new List<string>();

    FirstBootViewModel Vm(int profileErrors = 0, OpTicX.Engine.Install.OfflinePrograms offline = null, IRegistry reg = null)
    {
        var root = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (root != null && !File.Exists(Path.Combine(root.FullName, "OpTicX.sln"))) root = root.Parent;
        var ctx = new CliContext
        {
            Programs = ProgramList.Load(Path.Combine(root.FullName, "catalog-notes", "programs.yml")),
            Catalog = OpTicX.Engine.Catalog.CatalogLoader.LoadFromDirectory(Path.Combine(root.FullName, "catalog")),
            Winget = new Winget(winget, "winget.exe") { Offline = offline }, Registry = reg,
        };
        return new FirstBootViewModel(ctx, new Localizer(Path.Combine(Path.GetTempPath(), "opticx-" + Path.GetRandomFileName(), "l.txt"), new System.Globalization.CultureInfo("es-ES")), "seguro", true, "usb",
            (profile, laptop, disk, tell) => { tell("Ajuste 1 de 2", 0.5); applied.Add(profile + " " + (laptop ? "laptop" : "desktop") + " " + disk + " after " + winget.Calls.Count); return Task.FromResult(profileErrors); }, a => { a(); return Task.CompletedTask; });
    }

    [Fact]
    public void OffersRuntimesChecked_AppsAndRiskySettingsUnchecked_AndDoesNothingYet()
    {
        var vm = Vm();
        Assert.Equal(7, vm.Programs.Count); // every id exists in programs.yml
        Assert.Equal(3, vm.Programs.Count(p => p.IsChecked));
        Assert.Equal(2, vm.Settings.Count); // Defender and Windows Update
        Assert.DoesNotContain(vm.Settings, s => s.IsChecked);
        Assert.Empty(winget.Calls); Assert.Empty(applied);
    }

    [Fact]
    public async Task Run_InstallsTheCheckedPrograms_ThenTheProfile_AndNamesWhatFailed()
    {
        var vm = Vm();
        var first = vm.Programs.First(p => p.IsChecked);
        winget.Default = new CommandResult { ExitCode = 1, Output = "" };
        await vm.RunAsync();
        Assert.Equal(3, winget.Calls.Count);
        Assert.Equal(new[] { "seguro laptop flash after 3" }, applied);
        Assert.Contains(first.Name, vm.Failed);
        Assert.Equal(3, vm.Failed.Count);
        Assert.Equal(4, vm.Total); Assert.Equal(4, vm.At);
        Assert.Equal("Ajuste 1 de 2", vm.Detail);
    }

    [Fact]
    public async Task Run_LeavesTheProfileAlone_WhenUnchecked()
    {
        var vm = Vm();
        foreach (var p in vm.Programs) p.IsChecked = false;
        vm.ApplyProfile = false;
        await vm.RunAsync();
        Assert.Empty(winget.Calls); Assert.Empty(applied); Assert.Empty(vm.Failed);
    }

    [Fact]
    public async Task ProgramsOfTheIso_InstallWithoutWinget_AndTheirFolderGoes()
    {
        var dir = Path.Combine(Path.GetTempPath(), "opticx-prog-" + Path.GetRandomFileName()); Directory.CreateDirectory(dir);
        foreach (var f in new[] { "VC_redist.x64.exe", "VC_redist.x86.exe", "directx_Jun2010_redist.exe", "winrar-es.exe" }) File.WriteAllText(Path.Combine(dir, f), "");
        var run = new FakeCommandRunner(); run.Results[Path.Combine(dir, "VC_redist.x86.exe") + " /install /quiet /norestart"] = new CommandResult { ExitCode = 3010 };
        var vm = Vm(0, new OpTicX.Engine.Install.OfflinePrograms(run, dir, true));
        Assert.Equal(new[] { "MSI Afterburner", "Steam", "Discord" }, vm.Programs.Where(p => p.NeedsInternet).Select(p => p.Name));
        foreach (var p in vm.Programs.Where(p => p.NeedsInternet)) { p.IsChecked = true; p.Enabled = false; Assert.False(p.IsChecked); }
        vm.Programs.Single(p => p.Name.Contains("WinRAR")).IsChecked = true;
        await vm.RunAsync();
        Assert.Empty(vm.Failed); Assert.Empty(winget.Calls);
        Assert.Equal(5, run.Calls.Count); // DirectX: unpack, then its setup
        Assert.Equal(Path.Combine(dir, @"directx\DXSETUP.exe"), run.Calls[3].Key);
        Assert.False(Directory.Exists(dir));
    }

    [Fact]
    public void Gallery_OffersOnlyPicturesThatExist_EachWithAName()
    {
        var root = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (!File.Exists(Path.Combine(root.FullName, "OpTicX.sln"))) root = root.Parent;
        var dir = Path.Combine(Path.GetTempPath(), "opticx-wall-" + Path.GetRandomFileName()); var land = Directory.CreateDirectory(Path.Combine(dir, "gallery")).FullName;
        var web = Path.Combine(dir, "web"); Directory.CreateDirectory(Path.Combine(web, "Screen")); File.WriteAllText(Path.Combine(web, @"Screen\img102.jpg"), "");
        var pictures = Directory.GetFiles(Path.Combine(root.FullName, "assets", "wallpapers")).Where(f => !f.EndsWith(".txt")).ToArray();
        foreach (var f in pictures) File.WriteAllText(Path.Combine(land, Path.GetFileName(f)), "");
        var texts = File.ReadAllText(Path.Combine(root.FullName, @"src\OpTicX.App\Strings\Strings.en.xaml"));
        var g = new WallpaperGallery(dir, web, k => { Assert.Contains("\"" + k + "\"", texts); return k; }, 10, true);
        Assert.Equal(pictures.Length + 3, g.All.Count); // OpTicX, Windows' own, every free one and the one official picture there is
        Assert.Equal(new[] { "opticx", "windows", "img102" }, g.Shown.Select(i => i.Id));
        Assert.DoesNotContain(new WallpaperGallery(dir, web, k => k, 10, false).All, i => i.Id == WallpaperItem.Windows);
        Assert.Equal(g.All.Count, g.Groups.Sum(c => { g.Group = c; return g.Shown.Count; })); // each in one category
        g.Picked = g.Shown[0]; var kept = g.Picked;
        g.Group = g.Groups[0]; g.Picked = null; g.Group = null; // what a list sends when its items change
        Assert.Same(kept, g.Picked); Assert.Same(g.Groups[0], g.Group);
        g.AddOwn(@"C:\a\first.png"); g.AddOwn(@"C:\a\mine.png");
        Assert.Equal("mine.png", g.Picked.Name); Assert.Equal(pictures.Length + 4, g.All.Count); // one own picture at a time
        foreach (var c in g.Groups) { g.Group = c; Assert.Contains(g.Picked, g.Shown); }
        Directory.Delete(dir, true);
    }

    [Fact]
    public async Task Look_AndMenus_AreWrittenOnlyWhenRun()
    {
        var reg = new FakeRegistry(); var vm = Vm(0, null, reg);
        Assert.Empty(reg.Values);
        vm.Light = true; vm.StartLeft = true; vm.ApplyProfile = false;
        foreach (var p in vm.Programs) p.IsChecked = false;
        await vm.RunAsync();
        Assert.Empty(vm.Failed); Assert.Equal(1, vm.Done);
        Assert.Equal(1, reg.GetValue(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme"));
        Assert.Equal(0, reg.GetValue(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAl"));
        var menu = new DesktopMenu(reg, "x"); Assert.True(menu.IsOn); Assert.False(menu.IsFull);
    }

    [Fact]
    public void DesktopMenu_HasEveryEntryUnderItsGroup_AndGoesAway()
    {
        var reg = new FakeRegistry(); var m = new DesktopMenu(reg, @"C:\A b\o.exe"); const string root = @"HKCU\Software\Classes\Directory\Background\shell\OpTicX";
        m.Set(true, k => k); m.SetFull(true);
        Assert.Equal(new[] { "10", "11", "12", "13", "14", "15" }, reg.GetSubKeyNames(root + @"\shell"));
        Assert.Equal("\"C:\\A b\\o.exe\"", reg.GetValue(root + @"\shell\10\command", ""));
        Assert.Equal(7, reg.GetSubKeyNames(root + @"\shell\12\shell").Count);
        Assert.Equal("Menu.off", reg.GetValue(root + @"\shell\15\shell\13", "MUIVerb"));
        Assert.True(m.IsFull);
        m.Set(false); m.SetFull(false);
        Assert.Empty(reg.Values);
    }
}
