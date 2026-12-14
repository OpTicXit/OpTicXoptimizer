using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using OpTicX.App.Infrastructure;
using OpTicX.App.ViewModels;
using OpTicX.Engine.Engine;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Tools;
using Xunit;

public class DriverLatencyTests
{
    static KeyValuePair<ulong, double> C(ulong routine, double us) => new KeyValuePair<ulong, double>(routine, us);

    class Fake : IRoutineTrace
    {
        public KeyValuePair<ulong, double>[] Calls = new KeyValuePair<ulong, double>[0]; public int Lost, Stops;
        public void Start(Action<ulong, double> on) { foreach (var c in Calls) on(c.Key, c.Value); }
        public int Stop() { Stops++; return Lost; }
        public IReadOnlyList<KeyValuePair<ulong, string>> Drivers() => new[] { new KeyValuePair<ulong, string>(0xFFFFF80000002000, @"\SystemRoot\System32\drivers\ndis.sys"), new KeyValuePair<ulong, string>(0xFFFFF80000001000, @"\SystemRoot\System32\DriverStore\nvlddmkm.sys") };
    }
    readonly Fake trace = new Fake();
    DriverLatency Meter() => new DriverLatency { Trace = trace, Wait = _ => { }, Describe = f => f.EndsWith("ndis.sys") ? new KeyValuePair<string, string>("Net", "MS") : default(KeyValuePair<string, string>) };

    [Fact]
    public void AddsUpEachDriver_SlowestFirst()
    {
        trace.Calls = new[] { C(0xFFFFF80000002010, 50), C(0xFFFFF80000002fff, 150), C(0xFFFFF80000001000, 1500), C(0xFFFFF80000001abc, 400), C(0x10, 1) };
        var r = Meter().Measure();
        Assert.Equal(new[] { "nvlddmkm.sys", "ndis.sys", "" }, r.Drivers.Select(d => d.File));
        Assert.Equal(1.5, r.Drivers[0].WorstMs, 6); Assert.Equal(1.9, r.Drivers[0].TotalMs, 6); Assert.Equal(1, r.Drivers[0].Long); Assert.Equal("gpu", r.Drivers[0].Kind);
        Assert.Equal(2, r.Drivers[1].Count); Assert.Equal(0, r.Drivers[1].Long); Assert.Equal("Net", r.Drivers[1].Description); Assert.False(r.Lost);
    }

    [Fact]
    public void AlwaysStops()
    {
        var m = Meter(); m.Wait = _ => throw new IOException(); Assert.Throws<IOException>(() => m.Measure()); Assert.Equal(1, trace.Stops);
    }

    [Theory]
    [InlineData("rt640x64.sys", "network")] [InlineData("Netwtw14.sys", "network")] [InlineData("USBXHCI.SYS", "usb")] [InlineData("RTKVHD64.sys", "audio")] [InlineData("stornvme.sys", "disk")]
    [InlineData("ntoskrnl.exe", "system")] [InlineData("igdkmdn64.sys", "gpu")] [InlineData("ksomething.sys", "other")] [InlineData("", "other")]
    public void Kind(string file, string kind) => Assert.Equal(kind, DriverLatency.KindOf(file));

    [Theory]
    [InlineData(@"\SystemRoot\System32\drivers\a.sys", @"C:\Windows\System32\drivers\a.sys")] [InlineData(@"\??\D:\x\a.sys", @"D:\x\a.sys")] [InlineData(@"\Windows\System32\a.sys", @"C:\Windows\System32\a.sys")]
    public void Path_FromTheKernels(string kernel, string expected) => Assert.Equal(expected, DriverLatency.ToPath(kernel, @"C:\Windows"));

    [Theory]
    [InlineData("ce1dbfb4-137e-4da6-87b0-3f59aa102cbc", 68, 1100, true)] [InlineData("ce1dbfb4-137e-4da6-87b0-3f59aa102cbc", 67, 1100, true)]
    [InlineData("ce1dbfb4-137e-4da6-87b0-3f59aa102cbc", 46, 1100, false)] [InlineData("ce1dbfb4-137e-4da6-87b0-3f59aa102cbc", 68, 900, false)] [InlineData("2cb15d1d-5fc1-11d2-abe1-00a0c911f518", 68, 1100, false)]
    public void Parse_ReadsTheWindowsRecord(string provider, byte kind, long end, bool expected)
    {
        IntPtr rec = Marshal.AllocHGlobal(112), data = Marshal.AllocHGlobal(24);
        try
        {
            Marshal.Copy(new byte[112], 0, rec, 112); Marshal.Copy(new byte[24], 0, data, 24);
            Marshal.WriteInt64(rec, 16, end); Marshal.Copy(new Guid(provider).ToByteArray(), 0, rec + 24, 16); Marshal.WriteByte(rec, 45, kind); Marshal.WriteInt16(rec, 86, 16); Marshal.WriteIntPtr(rec, 96, data);
            Marshal.WriteInt64(data, 0, 1000); Marshal.WriteInt64(data, 8, unchecked((long)0xFFFFF80000001000));
            Assert.Equal(expected, RoutineTrace.Parse(rec, 10000000, out var routine, out var us));
            if (expected) { Assert.Equal(0xFFFFF80000001000, routine); Assert.Equal(10, us, 6); }
        }
        finally { Marshal.FreeHGlobal(rec); Marshal.FreeHGlobal(data); }
    }

    [Fact]
    public async Task Page_BlamesOnlyWhenItIsSlow()
    {
        var file = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var vm = new LatencyViewModel(new CliContext { Latency = Meter() }, new Localizer(file, new CultureInfo("es-ES")), new OperationRunner());
        vm.OnShown(); await vm.Current; Assert.Equal("how", Assert.Single(vm.Rows).Id);
        async Task<ToolRow> Go() { vm.Actions[0].Command.Execute(null); await vm.Current; return vm.Rows[0]; }
        trace.Calls = new[] { C(0xFFFFF80000002010, 90) }; var v = await Go(); Assert.Equal("Latency.Good", v.Title); Assert.Equal(ToolState.Good, v.StateKind); Assert.Equal("", v.Warning);
        trace.Calls = new[] { C(0xFFFFF80000002010, 1200) }; v = await Go(); Assert.Equal("Latency.Fix.network", v.Note); Assert.Equal(ToolState.Bad, v.StateKind); Assert.Equal("Latency.Once", v.Warning);
        trace.Calls = Enumerable.Repeat(C(0xFFFFF80000002010, 700), 5).ToArray(); trace.Lost = 1; v = await Go(); Assert.Equal(ToolState.Warn, v.StateKind); Assert.Equal("Latency.Lost", v.Warning);
        trace.Calls = new KeyValuePair<ulong, double>[0]; Assert.Equal("Latency.None", (await Go()).Title);
    }
}
