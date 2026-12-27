using System;
using System.Collections.Generic;
using System.Text;
using OpTicX.Engine.SystemAccess;
using Xunit;

public class SensorSourcesTests
{
    static KeyValuePair<string, double> E(int pid, string luid, int eng, string type, double v) =>
        new KeyValuePair<string, double>("pid_" + pid + "_luid_0x00000000_" + luid + "_phys_0_eng_" + eng + "_engtype_" + type, v);

    [Fact]
    public void GpuUse_IsTheBusiestChip_NotTheSumOfAll()
    {
        var r = WindowsCounters.Busiest(new[]
        {
            E(1, "0x0000B162", 0, "3D", 30), E(2, "0x0000B162", 0, "3D", 10), // integrated: 40
            E(3, "0x0000B597", 0, "3D", 25), E(3, "0x0000B597", 5, "VideoDecode", 60), // dedicated: video engine 60
            new KeyValuePair<string, double>("not an engine", 99),
        });
        Assert.Equal(60, r);
        Assert.Equal(100, WindowsCounters.Busiest(new[] { E(1, "a", 0, "3D", 80), E(2, "a", 0, "3D", 70) }));
        Assert.Equal(0, WindowsCounters.Busiest(new KeyValuePair<string, double>[0]));
    }

    [Fact]
    public void CpuUse_IsBusyTime_AndNothingTheFirstTime()
    {
        Assert.Equal(26, WindowsCounters.Busy(74, 100).Value, 3);
        Assert.Equal(0, WindowsCounters.Busy(100, 100)); Assert.Equal(100, WindowsCounters.Busy(0, 100));
        Assert.Null(WindowsCounters.Busy(0, 0)); Assert.Null(WindowsCounters.Busy(101, 100));
        using (var c = new WindowsCounters())
        {
            Assert.Null(c.CpuPercent()); // since when? nothing to compare with yet
            System.Threading.Thread.Sleep(200);
            Assert.InRange(c.CpuPercent().Value, 0, 100);
        }
    }

    static double? Zones(BoardZones b, params double[] c)
    {
        var l = new List<KeyValuePair<string, double>>();
        for (var i = 0; i < c.Length; i++) l.Add(new KeyValuePair<string, double>("tz" + i, c[i]));
        return b.Hottest(l);
    }

    [Fact]
    public void Desktop_ABoardZoneThatNeverMoves_IsNotATemperature()
    {
        var b = new BoardZones(false);
        for (var i = 0; i < 100; i++) Assert.Null(Zones(b, 16.9, 27.9));
        Assert.Null(Zones(b, 16.9, 28.1)); // rounding, not a change
        Assert.Equal(40.9, Zones(b, 16.9, 40.9)); // the second one does move: from now on it counts, and the other still does not
        Assert.Equal(27.9, Zones(b, 16.9, 27.9)); // back where it was: still a real one
    }

    [Fact]
    public void Laptop_BoardZonesCountFromTheStart_AndNonsenseNever()
    {
        Assert.Equal(82.1, Zones(new BoardZones(true), 27.9, 82.1));
        Assert.Null(Zones(new BoardZones(true), -273.15, 200, double.NaN));
    }

    static byte[] Block(uint version, params (string name, uint src, float v)[] entries)
    {
        const int header = 32, size = 1324;
        var b = new byte[header + entries.Length * size];
        BitConverter.GetBytes(0x4D41484Du).CopyTo(b, 0);
        BitConverter.GetBytes(version).CopyTo(b, 4);
        BitConverter.GetBytes(header).CopyTo(b, 8);
        BitConverter.GetBytes(entries.Length).CopyTo(b, 12);
        BitConverter.GetBytes(size).CopyTo(b, 16);
        for (var i = 0; i < entries.Length; i++)
        {
            var at = header + i * size;
            Encoding.ASCII.GetBytes(entries[i].name).CopyTo(b, at);
            BitConverter.GetBytes(entries[i].v).CopyTo(b, at + 1300);
            BitConverter.GetBytes(entries[i].src).CopyTo(b, at + 1320);
        }
        return b;
    }

    [Fact]
    public void Afterburner_CpuTemperature_ByIdOrByName()
    {
        Assert.Equal(71.5, AfterburnerMonitoring.CpuTemp(Block(0x20000, ("GPU temperature", 0, 60), ("CPU temperature", 0x80, 71.5f))));
        Assert.Equal(64, AfterburnerMonitoring.CpuTemp(Block(0x10000, ("GPU temperature", 0, 60), ("CPU temperature", 0, 64))));
        Assert.Null(AfterburnerMonitoring.CpuTemp(Block(0x20000, ("CPU temperature", 0x80, float.MaxValue)))); // no reading
        Assert.Null(AfterburnerMonitoring.CpuTemp(Block(0x20000, ("GPU temperature", 0, 60))));
        // One per core, the first without a reading: the hottest of the rest.
        Assert.Equal(66, AfterburnerMonitoring.CpuTemp(Block(0x20000, ("CPU1 temperature", 0x80, float.MaxValue), ("CPU2 temperature", 0x80, 66), ("CPU temperature", 0x80, 61))));
        Assert.Null(AfterburnerMonitoring.CpuTemp(new byte[64]));
        Assert.Null(AfterburnerMonitoring.CpuTemp(null));
        var cut = Block(0x20000, ("CPU temperature", 0x80, 50)); Array.Resize(ref cut, 600); // truncated: no crash
        Assert.Null(AfterburnerMonitoring.CpuTemp(cut));
    }
}
