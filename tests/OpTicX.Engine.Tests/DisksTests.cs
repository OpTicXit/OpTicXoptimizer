using System;
using System.IO;
using OpTicX.Engine.Tools;
using Xunit;

namespace OpTicX.Engine.Tests;

public class DisksTests : IDisposable
{
    readonly string dir = Path.Combine(Path.GetTempPath(), "opticx-disks-" + Guid.NewGuid().ToString("N"));
    public DisksTests() => Directory.CreateDirectory(dir);
    public void Dispose() => Directory.Delete(dir, true);

    [Theory]
    [InlineData(3, 11, 7200, "hdd")] [InlineData(0, 11, 5400, "hdd")] [InlineData(4, 11, 0, "ssd")] [InlineData(4, 17, 0, "nvme")]
    [InlineData(0, 17, 0, "nvme")] [InlineData(3, 7, 5400, "usb")] [InlineData(0, 8, 0, "unknown")]
    public void Kind_FromMediaAndBus(int media, int bus, int spindle, string kind) => Assert.Equal(kind, Disks.Kind(media, bus, spindle));

    [Fact]
    public void Speed_MeasuresAndAlwaysDeletesItsFile()
    {
        var r = Disks.Speed(dir, 8L << 20);
        Assert.True(r.ReadMBs > 0 && r.WriteMBs > 0 && r.RandomMBs > 0);
        Assert.Empty(Directory.GetFiles(dir));
        Assert.ThrowsAny<IOException>(() => Disks.Speed(Path.Combine(dir, "missing"), 8L << 20));
        Assert.Throws<ArgumentException>(() => Disks.Optimize(null, "C:\\ & x"));
    }
}
