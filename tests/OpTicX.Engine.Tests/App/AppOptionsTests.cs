using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Xml.Linq;
using OpTicX.App.Infrastructure;
using OpTicX.App.ViewModels;
using OpTicX.Engine.Install;
using Xunit;

public class AppOptionsTests : IDisposable
{
    readonly string dir = Path.Combine(Path.GetTempPath(), "opticx-opt-" + Guid.NewGuid().ToString("N"));
    string FilePath => Path.Combine(dir, "app.txt");
    static readonly Rect Screen = new Rect(0, 0, 1920, 1080);
    public void Dispose() { if (Directory.Exists(dir)) Directory.Delete(dir, true); }

    class FakeStartup : IStartupTask
    {
        public bool Available { get; set; } = true; public bool IsOn { get; set; } public bool Fails;
        public void Set(bool on) { if (Fails) throw new InvalidOperationException("x"); IsOn = on; }
    }
    readonly List<string> told = new List<string>();
    SettingsViewModel Vm(IStartupTask t) => new SettingsViewModel(new Localizer(Path.Combine(dir, "l.txt"), new CultureInfo("es-ES")), null, () => true, 26100, null, () => 0, told.Add, null, new OperationRunner()) { Startup = t, Options = new AppOptions(FilePath) };

    [Fact]
    public void EverythingStartsOff_AndIsRemembered()
    {
        var o = new AppOptions(FilePath);
        Assert.False(o.CloseToTray || o.SoftwareDrawing); Assert.True(o.RememberWindow);
        o.CloseToTray = true; o.SoftwareDrawing = true; o.SoftwareDrawing = false;
        o = new AppOptions(FilePath); Assert.True(o.CloseToTray); Assert.False(o.SoftwareDrawing);
        File.WriteAllText(FilePath, "junk\n=\nclose-to-tray=maybe"); Assert.False(new AppOptions(FilePath).CloseToTray);
    }

    [Fact]
    public void TheWindowComesBack_OnlyWhereItCanBeReached()
    {
        var o = new AppOptions(FilePath);
        o.RememberWindow = false; o.SaveWindow(new Rect(10, 20, 1200, 700), false); Assert.Null(o.Window(Screen, out _)); // asked not to remember
        o.RememberWindow = true; o.SaveWindow(Rect.Empty, false); Assert.Null(o.Window(Screen, out _));
        o.SaveWindow(new Rect(-1500, 20.4, 1200, 700), true);
        o = new AppOptions(FilePath);
        Assert.Equal(new Rect(-1500, 20, 1200, 700), o.Window(new Rect(-1920, 0, 3840, 1080), out var max)); Assert.True(max);
        Assert.Null(o.Window(Screen, out _)); // that screen is gone
        o.SaveWindow(new Rect(0, 0, 5000, 4000), false); Assert.Equal(Screen, o.Window(Screen, out _));
        File.WriteAllText(FilePath, "window=a b c d"); Assert.Null(new AppOptions(FilePath).Window(Screen, out _));
        o.RememberWindow = false; o.RememberWindow = true; Assert.Null(o.Window(Screen, out _)); // turning it off forgets
    }

    [Fact]
    public void StartWithWindows_ShowsWhatWindowsSays()
    {
        var t = new FakeStartup(); var vm = Vm(t);
        Assert.True(vm.CanStartWithWindows); Assert.False(vm.StartWithWindows);
        vm.StartWithWindows = true; Assert.True(t.IsOn); Assert.True(vm.StartWithWindows); Assert.Empty(told);
        t.Fails = true; vm.StartWithWindows = false; Assert.True(vm.StartWithWindows); Assert.Equal(new[] { "Settings.StartupFailed" }, told);
        Assert.False(Vm(null).CanStartWithWindows); Assert.False(Vm(new FakeStartup { Available = false, IsOn = true }).StartWithWindows);
        bool? drawn = null; vm.SoftwareDrawingChanged = v => drawn = v; vm.SoftwareDrawing = true; Assert.True(drawn); Assert.True(new AppOptions(FilePath).SoftwareDrawing);
    }

    [Fact]
    public void TheTask_OnlyForTheInstalledApp_AndAlsoOnBattery()
    {
        Assert.True(new StartupTask(@"C:\Program Files\OpTicXoptimizer\OpTicXoptimizer.exe", @"C:\Program Files\OpTicXoptimizer").Available);
        Assert.False(new StartupTask(@"C:\Temp\OpTicXoptimizer.exe", @"C:\Program Files\OpTicXoptimizer").Available);
        Assert.False(new StartupTask(@"C:\Program Files\OpTicXoptimizer\sub\..\..\x\a.exe", @"C:\Program Files\OpTicXoptimizer").Available);
        Assert.Throws<InvalidOperationException>(() => new StartupTask(@"C:\Temp\a.exe", @"C:\x").Set(true)); // refused before reaching Windows
        XNamespace n = "http://schemas.microsoft.com/windows/2004/02/mit/task";
        var x = XDocument.Parse(StartupTask.Xml(@"C:\A & B\a.exe", "S-1-5-21-1"));
        Assert.Equal(@"C:\A & B\a.exe", x.Root.Element(n + "Actions").Element(n + "Exec").Element(n + "Command").Value);
        Assert.Equal("false", x.Root.Element(n + "Settings").Element(n + "DisallowStartIfOnBatteries").Value);
    }
}
