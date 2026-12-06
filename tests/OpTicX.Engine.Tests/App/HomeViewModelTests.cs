using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using OpTicX.App.Infrastructure;
using OpTicX.App.Profiles;
using OpTicX.App.ViewModels;
using OpTicX.Engine.Backup;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Engine;
using OpTicX.Engine.Overclock;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

public class HomeViewModelTests : AppRowsFixture
{
    string File_() { Directory.CreateDirectory(dir); return Path.Combine(dir, "profile.txt"); }

    class ManualTimer : IDisposable { public Action Tick; public void Dispose() { } }
    class FakeHw : IHardwareSource { public HardwareInfo Info = new HardwareInfo { Cpu = new CpuInfo { Name = "CPU X", Cores = 2, Threads = 4 }, TotalRamBytes = 4L << 30 }; public HardwareInfo Read() => Info; }

    Action<string> opened; int toProfiles; ActivityLog activity; FakeHw hw = new FakeHw();
    LiveReadings live;
    LiveReadings Live() => live ?? (live = new LiveReadings(new FakeCounters(), () => new List<DriveUsage> { new DriveUsage { Name = "C:\\", TotalBytes = 100L << 30, FreeBytes = 40L << 30 } }, (_, a) => new ManualTimer { Tick = a }));

    HomeViewModel Home(List<TweakRowViewModel> rows, string profile)
    {
        var f = File_();
        if (profile != null) File.WriteAllText(f, profile);
        activity = activity ?? new ActivityLog(Path.Combine(dir, "activity.txt"));
        return new HomeViewModel(rows, f, loc, () => toProfiles++, id => opened?.Invoke(id), Live(), activity, hw, () => "Windows 11 Pro (26100)", "Ana");
    }

    [Fact]
    public async Task Gauge_ExcludesNotCompatible()
    {
        incompatible.Add("d");
        var rows = Rows(Def("a", "seguro"), Def("b", "seguro"), Def("c", "seguro"), Def("d", "seguro"));
        await rows[0].ToggleAsync(); await rows[1].ToggleAsync();
        var h = Home(rows, "seguro");
        Assert.Equal(2, h.GaugeApplied);
        Assert.Equal(3, h.GaugeTotal);
        Assert.Equal(2.0 / 3, h.GaugeValue, 6);
        Assert.Equal("Ana", h.UserName);
    }

    [Fact]
    public void Gauge_NoProfile_ZeroAndOptimizeGoesToProfiles()
    {
        var h = Home(Rows(Def("a", "seguro")), null);
        Assert.Equal(0, h.GaugeValue);
        h.Optimize.Execute(null);
        Assert.Equal(1, toProfiles);
    }

    [Fact]
    public void Optimize_WithProfile_OpensReview()
    {
        string got = null; opened = id => got = id;
        Home(Rows(Def("a", "seguro")), "seguro").Optimize.Execute(null);
        Assert.Equal("seguro", got);
    }

    [Fact]
    public void Recent_TakesLastFive()
    {
        activity = new ActivityLog(Path.Combine(dir, "activity.txt"));
        for (int i = 1; i <= 7; i++) activity.Append(ActivityKind.Apply, "t" + i, true);
        var h = Home(Rows(Def("a", "seguro")), null);
        Assert.Equal(5, h.Recent.Count);
        Assert.Equal("t7", h.Recent[0].Target);
    }

    [Fact]
    public async Task System_UnknownValuesShowDash()
    {
        hw.Info = new HardwareInfo();
        var h = Home(Rows(Def("a", "seguro")), null);
        await h.SystemLoaded;
        Assert.Equal("—", h.System.First(l => l.LabelKey == "Home.Sys.Cpu").Value);
        Assert.Equal("Windows 11 Pro (26100)", h.System.First(l => l.LabelKey == "Home.Sys.Windows").Value);
    }

    [Fact]
    public async Task System_ShowsCpuAndRam()
    {
        var h = Home(Rows(Def("a", "seguro")), null);
        await h.SystemLoaded;
        Assert.Equal("CPU X (2/4)", h.System.First(l => l.LabelKey == "Home.Sys.Cpu").Value);
    }

    [Fact]
    public void ShownHidden_StartsAndStopsLive()
    {
        var h = Home(Rows(Def("a", "seguro")), null);
        h.OnShown(); Assert.True(h.Live.IsRunning);
        h.OnHidden(); Assert.False(h.Live.IsRunning);
    }

    [Fact]
    public async Task Home_Counts()
    {
        var rows = Rows(Def("a", "seguro"), Def("b", "seguro"), Def("c", "seguro"));
        await rows[0].ToggleAsync();
        await rows[1].ToggleAsync();
        fakes["b"].Value = "7"; rows[1].Refresh(); // Windows reverted it: originals are still saved
        var h = Home(rows, "seguro");
        h.Refresh();
        Assert.Equal(1, h.AppliedCount);
        Assert.Equal(1, h.NotAppliedCount);
        Assert.Equal(1, h.RevertedByWindowsCount);
    }

    [Fact]
    public void Home_NoProfileFile_LabelNone()
    {
        var h = Home(Rows(Def("a", "seguro")), null);
        Assert.Null(h.ProfileId);
        Assert.Equal("None", h.ProfileLabel);
        loc.Language = "es";
        Assert.Equal("Ninguno", h.ProfileLabel);
    }

    [Fact]
    public void Home_Label_ProfileCustomized_ES()
    {
        loc.Language = "es";
        Assert.Equal("Competitivo (personalizado)", Home(Rows(Def("a", "competitivo")), "competitivo").ProfileLabel);
    }

    [Fact]
    public void Home_Label_ProfileCustomized_EN() =>
        Assert.Equal("Competitive (customized)", Home(Rows(Def("a", "competitivo")), "competitivo").ProfileLabel);

    [Fact]
    public void Home_Label_Torneo_EN() =>
        Assert.Equal("Tournament", Home(Rows(Def("a", "torneo", optIn: true)), "torneo").ProfileLabel);

    [Fact]
    public void ProfileNames_IdsEqualKnownProfiles() =>
        Assert.Equal(CatalogValidator.KnownProfiles.ToList(), ProfileNames.Ids.ToList());
}
