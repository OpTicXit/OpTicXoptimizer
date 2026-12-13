using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using OpTicX.App.Infrastructure;
using OpTicX.App.ViewModels;
using OpTicX.Engine.Analysis;
using OpTicX.Engine.Engine;
using OpTicX.Engine.Overclock;
using OpTicX.Engine.SystemAccess;
using Xunit;

// No test reaches the load phase of the short test: that would start real CPU threads.
public class AnalysisViewModelTests : IDisposable
{
    class Counters : ILiveCounters { public double Cpu = 60; public double? CpuPercent() => Cpu; public double? GpuPercent() => 0; public long? AvailableRamBytes() => 1; }
    class Sensors : ISensorReader { public double C = 50; public SensorSnapshot Read() => new SensorSnapshot { CpuTempC = C, CpuMhz = 4000 }; }
    class Hw : IHardwareSource { public HardwareInfo Read() => new HardwareInfo { Cpu = new CpuInfo { Name = "c" }, TotalRamBytes = 8L << 30 }; }
    class Nothing : IDisposable { public void Dispose() { } }

    readonly string dir = Path.Combine(Path.GetTempPath(), "opticx-avm-" + Guid.NewGuid().ToString("N"));
    readonly Sensors sensors = new Sensors();
    Action tick; bool battery, answer = true;
    readonly CliContext ctx;

    public AnalysisViewModelTests() { Directory.CreateDirectory(dir); ctx = new CliContext { Hardware = new Hw(), Analyses = new AnalysisStore(Path.Combine(dir, "a.json")) }; }
    public void Dispose() => Directory.Delete(dir, true);

    AnalysisViewModel Vm()
    {
        System.Threading.SynchronizationContext.SetSynchronizationContext(null); // results arrive at once
        return new AnalysisViewModel(ctx, new Localizer(Path.Combine(dir, "l.txt"), new CultureInfo("es-ES")), _ => answer,
        () => new LiveReadings(new Counters(), () => new List<DriveUsage>(), (_, a) => { tick = a; return new Nothing(); }, sensors), () => battery);
    }

    [Fact]
    public void Play_SavesAndUsesTheResult()
    {
        var vm = Vm(); var changed = 0; vm.Changed += () => changed++;
        vm.StartPlay.Execute(null);
        for (var i = 0; i < 320; i++) { sensors.C = i < 15 ? 45 : 84; tick(); }
        Assert.True(vm.IsRunning);
        vm.OnHidden(); Assert.True(vm.IsRunning); // playing: the window is expected to be hidden
        vm.Stop.Execute(null);
        Assert.False(vm.IsRunning); Assert.Equal(1, changed);
        Assert.Equal(ThermalState.Warm, ctx.Analysis.Cpu);
        Assert.Equal(84, new AnalysisStore(Path.Combine(dir, "a.json")).Load(() => ctx.Analysis.Hardware, DateTime.UtcNow).CpuLoadC);
    }

    [Fact]
    public void Short_Asks_AndStopsWhenHidden_Hot_OrUnplugged()
    {
        var vm = Vm();
        answer = false; vm.StartShort.Execute(null); Assert.False(vm.IsRunning); answer = true;
        vm.StartShort.Execute(null); tick(); tick(); vm.OnHidden();
        Assert.False(vm.IsRunning); Assert.Null(ctx.Analysis);
        vm.StartShort.Execute(null); tick(); battery = true; tick();
        Assert.False(vm.IsRunning); Assert.Null(ctx.Analysis);
        vm.StartShort.Execute(null); Assert.False(vm.IsRunning); // on battery it does not start
        battery = false; vm.StartShort.Execute(null); tick(); sensors.C = 100; tick();
        Assert.False(vm.IsRunning); Assert.Equal(ThermalState.Hot, ctx.Analysis.Cpu);
    }
}
