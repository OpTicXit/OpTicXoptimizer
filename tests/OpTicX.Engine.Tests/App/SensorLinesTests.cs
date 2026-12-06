using System.Collections.Generic;
using OpTicX.App.ViewModels;
using OpTicX.Engine.SystemAccess;
using Xunit;

public class SensorLinesTests
{
    static string T(string k) => k;

    [Fact]
    public void Missing_readings_say_why_never_a_number()
    {
        var s = new SensorSnapshot();
        Assert.Equal(new[] { "CPU: Live.NoCpuTemp", "Live.NoGpuSensors", "Live.NoDiskSensors" }, SensorLines.Temps(s, T));
        Assert.Equal(new[] { "CPU: —" }, SensorLines.Clocks(s, T));
        Assert.Equal(new[] { "Live.Waiting" }, SensorLines.Temps(null, T));
    }

    [Fact]
    public void Full_readings_are_formatted()
    {
        var s = new SensorSnapshot
        {
            CpuMhz = 4275, CpuTempC = 70,
            Gpus = new List<GpuSensors> { new GpuSensors { Name = "RTX", TempC = 59, HotspotC = 76, CoreMhz = 1875, MemMhz = 6801, PowerW = 65, FanPercent = 30, FanRpm = 1346, LoadPercent = 33, VramUsedBytes = 2147483648, VramTotalBytes = 8589934592 } },
            Disks = new List<DiskSensors> { new DiskSensors { Name = "SSD", TempC = 38, WearPercent = 3 } },
        };
        Assert.Equal(new[] { "CPU: 70 °C", "RTX: 59 °C · Live.Hotspot 76 °C", "SSD: 38 °C" }, SensorLines.Temps(s, T));
        Assert.Equal(new[] { "CPU: 4275 MHz", "RTX: Live.Core 1875 MHz · Live.Memory 6801 MHz · 65 W · Live.Fan 30 % / 1346 RPM · Live.Load 33 % · VRAM 2.0/8.0 GB", "SSD: Live.Wear 3 %" }, SensorLines.Clocks(s, T));
    }
}
