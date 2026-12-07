using System.Collections.Generic;
using System.Linq;
using OpTicX.App.Monitor;
using OpTicX.Engine.SystemAccess;
using Xunit;

public class MonitorSeriesTests
{
    static LiveSample S(double? cpuTemp = null, double? gpu = null, params GpuSensors[] gpus)
    {
        var s = new SensorSnapshot { CpuTempC = cpuTemp };
        s.Gpus.AddRange(gpus);
        return new LiveSample { Cpu = 10, Gpu = gpu, AvailableRam = 6L << 30, Sensors = s };
    }

    [Fact] public void Series_EmptyHistory_AllDashes()
    {
        var f = MonitorSeries.Build(new List<LiveSample>(), 8L << 30);
        Assert.Equal("—", f.CpuLoad.Value); Assert.Equal("—", f.CpuTemp.Peak); Assert.Empty(f.CpuMhz.Points);
        Assert.Equal("—", f.RamText);
        Assert.Single(f.Gpus); Assert.Null(f.Gpus[0].Name); Assert.False(f.Gpus[0].Load.HasData);
        Assert.Empty(f.Disks);
    }

    [Fact] public void Series_PeakIsMaxOfWindow()
    {
        var f = MonitorSeries.Build(new[] { S(50), S(70), S(60) }, 8L << 30);
        Assert.Equal("60 °C", f.CpuTemp.Value);
        Assert.Equal("70 °C", f.CpuTemp.Peak);
        Assert.Equal(new[] { 0.5, 0.7, 0.6 }, f.CpuTemp.Points.ToArray());
        Assert.Equal("25 %", f.Ram.Value);
        Assert.Equal("2.0 / 8.0 GB", f.RamText);
    }

    [Fact] public void Series_TwoGpus_KeptApartByName()
    {
        var f = MonitorSeries.Build(new[] {
            S(null, 5, new GpuSensors { Name = "iGPU", TempC = 40 }, new GpuSensors { Name = "RTX", TempC = 70, CoreMhz = 1500 }),
            S(null, 5, new GpuSensors { Name = "RTX", TempC = 80, CoreMhz = 1800 }) }, 8L << 30);
        Assert.Equal(new[] { "iGPU", "RTX" }, f.Gpus.Select(g => g.Name).ToArray());
        Assert.Equal("—", f.Gpus[0].Temp.Value); // missing in the last sample
        Assert.Equal("40 °C", f.Gpus[0].Temp.Peak);
        Assert.Equal(new[] { 0.7, 0.8 }, f.Gpus[1].Temp.Points.ToArray());
        Assert.Equal("1800 MHz", f.Gpus[1].Core.Peak);
        Assert.Equal(1.0, f.Gpus[1].Core.Points.Last());
    }

    [Fact] public void Series_NoGpuSensors_FallsBackToCounterLoad()
    {
        var f = MonitorSeries.Build(new[] { S(null, 30), S(null, 40) }, 8L << 30);
        Assert.Single(f.Gpus);
        Assert.Null(f.Gpus[0].Name);
        Assert.Equal("40 %", f.Gpus[0].Load.Value);
        foreach (var m in new[] { f.Gpus[0].Temp, f.Gpus[0].Hotspot, f.Gpus[0].Core, f.Gpus[0].Mem, f.Gpus[0].Power, f.Gpus[0].Fan })
        { Assert.NotNull(m); Assert.False(m.HasData); Assert.Equal("—", m.Value); } // hidden rows, never blank ones
    }

    [Fact] public void Series_MissingSamplesSkipped()
    {
        var f = MonitorSeries.Build(new[] { S(50), S(null), S(60) }, 8L << 30);
        Assert.Equal(new[] { 0.5, 0.6 }, f.CpuTemp.Points.ToArray());
    }

    [Fact] public void Series_NoTotalRam_RamIsDash()
    {
        var f = MonitorSeries.Build(new[] { S(50) }, 0);
        Assert.Equal("—", f.Ram.Value); Assert.Equal("—", f.RamText);
    }
}
