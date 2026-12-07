using System;
using System.Collections.Generic;
using OpTicX.App.ViewModels;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

public class MonitorViewModelTests
{
    class ManualTimer : IDisposable { public Action Tick; public void Dispose() { } }

    [Fact] public void Monitor_Sample_UpdatesFrame_AndDrives()
    {
        System.Threading.SynchronizationContext.SetSynchronizationContext(null); // apply samples inline
        ManualTimer t = null;
        var live = new LiveReadings(new FakeCounters { Cpu = 42 }, () => new List<DriveUsage> { new DriveUsage { Name = "C:\\", TotalBytes = 100L << 30, FreeBytes = 40L << 30 } },
            (_, a) => t = new ManualTimer { Tick = a });
        var vm = new MonitorViewModel(live, () => 8L << 30, new OpTicX.App.Infrastructure.Localizer(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "opticx-" + System.IO.Path.GetRandomFileName(), "language.txt"), new System.Globalization.CultureInfo("en-US")));
        Assert.Equal("—", vm.Frame.CpuLoad.Value);
        vm.OnShown();
        t.Tick(); t.Tick(); // the first read is the dropped warm-up
        Assert.Equal("42 %", vm.Frame.CpuLoad.Value);
        Assert.False(vm.HasGpuSensors);
        Assert.Single(vm.Drives);
        Assert.StartsWith("C:\\", vm.Drives[0]);
    }
}
