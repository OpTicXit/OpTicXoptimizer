using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using OpTicX.App.Infrastructure;
using OpTicX.App.ViewModels;
using OpTicX.Engine.Backup;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Engine;
using OpTicX.Engine.Tests.Fakes;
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
        public int Discarded { get; set; }
        public List<LoadedDriver> Loaded = new List<LoadedDriver> { new LoadedDriver { Start = 0xFFFFF80000002000, Size = 0x1000, File = @"\SystemRoot\System32\drivers\ndis.sys" }, new LoadedDriver { Start = 0xFFFFF80000001000, Size = 0x1000, File = @"\SystemRoot\System32\DriverStore\nvlddmkm.sys" } };
        public IReadOnlyList<LoadedDriver> Drivers() => Loaded.ToList();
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

    // The report that read 11,287,773 ms: one record with a start time of 0.
    [Fact]
    public void ImpossibleTimes_AreLeftOut_AndCounted()
    {
        trace.Discarded = 2; trace.Calls = new[] { C(0xFFFFF80000002010, 90), C(0xFFFFF80000002010, 11287773e3), C(0xFFFFF80000002010, double.NaN), C(0xFFFFF80000002010, -5) };
        var r = Meter().Measure();
        Assert.Equal(0.09, Assert.Single(r.Drivers).WorstMs, 6); Assert.Equal(1, r.Drivers[0].Count); Assert.Equal(5, r.Discarded);
    }

    [Fact]
    public void Culprit_IsTheOneThatRepeats_NotASingleSpike()
    {
        trace.Calls = Enumerable.Repeat(C(0xFFFFF80000002010, 900), 50).Concat(new[] { C(0xFFFFF80000001000, 3000) }).ToArray();
        var r = Meter().Measure(); Assert.Equal("nvlddmkm.sys", r.Drivers[0].File); Assert.Equal("ndis.sys", r.Culprit.File);
        trace.Calls = new[] { C(0xFFFFF80000001000, 3000), C(0xFFFFF80000002010, 50) }; Assert.Equal("nvlddmkm.sys", Meter().Measure().Culprit.File);
    }

    [Fact]
    public void AddressOutsideEveryDriver_BlamesNobody_AndLateDriversAreFound()
    {
        trace.Calls = new[] { C(0xFFFFF80000003000, 700), C(0xFFFFF80000009010, 20) };
        var m = Meter(); m.Wait = _ => trace.Loaded.Add(new LoadedDriver { Start = 0xFFFFF80000009000, Size = 0x100, File = @"\SystemRoot\late.sys" });
        Assert.Equal(new[] { "", "late.sys" }, m.Measure().Drivers.Select(d => d.File));
        trace.Loaded.Clear(); Assert.Empty(Meter().Measure().Drivers);
    }

    [Fact]
    public void Sleep_IsNoticed()
    {
        double now = 0; var m = Meter(); m.Clock = () => now; m.Wait = _ => now += 60; Assert.False(m.Measure().Interrupted);
        m.Wait = _ => now += 4000; var r = m.Measure(); Assert.True(r.Interrupted); Assert.Equal(4000, r.Seconds, 6);
    }

    // Read only: the list Windows gives for real.
    [Fact]
    public void RealDrivers_HaveSizeAndFile()
    {
        IReadOnlyList<LoadedDriver> all;
        try { all = new RoutineTrace().Drivers(); } catch (System.ComponentModel.Win32Exception) { return; } // not administrator: Windows refuses the privilege
        Assert.All(all, d => { Assert.True(d.Size > 0); Assert.False(string.IsNullOrEmpty(d.File)); });
        if (all.Count > 0) Assert.Contains(all, d => d.File.EndsWith("ntoskrnl.exe", StringComparison.OrdinalIgnoreCase));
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
    [InlineData("ce1dbfb4-137e-4da6-87b0-3f59aa102cbc", 68, 1100, true)] [InlineData("ce1dbfb4-137e-4da6-87b0-3f59aa102cbc", 68, 1100, false, 0)] [InlineData("ce1dbfb4-137e-4da6-87b0-3f59aa102cbc", 68, 1100, false, 899)] [InlineData("ce1dbfb4-137e-4da6-87b0-3f59aa102cbc", 67, 1100, true)]
    [InlineData("ce1dbfb4-137e-4da6-87b0-3f59aa102cbc", 46, 1100, false)] [InlineData("ce1dbfb4-137e-4da6-87b0-3f59aa102cbc", 68, 900, false)] [InlineData("2cb15d1d-5fc1-11d2-abe1-00a0c911f518", 68, 1100, false)]
    public void Parse_ReadsTheWindowsRecord(string provider, byte kind, long end, bool expected, long entry = 1000)
    {
        IntPtr rec = Marshal.AllocHGlobal(112), data = Marshal.AllocHGlobal(24);
        try
        {
            Marshal.Copy(new byte[112], 0, rec, 112); Marshal.Copy(new byte[24], 0, data, 24);
            Marshal.WriteInt64(rec, 16, end); Marshal.Copy(new Guid(provider).ToByteArray(), 0, rec + 24, 16); Marshal.WriteByte(rec, 45, kind); Marshal.WriteInt16(rec, 86, 16); Marshal.WriteIntPtr(rec, 96, data);
            Marshal.WriteInt64(data, 0, entry); Marshal.WriteInt64(data, 8, unchecked((long)0xFFFFF80000001000));
            Assert.Equal(expected, RoutineTrace.Parse(rec, 10000000, 900, out var routine, out var us));
            if (expected) { Assert.Equal(0xFFFFF80000001000, routine); Assert.Equal(10, us, 6); }
        }
        finally { Marshal.FreeHGlobal(rec); Marshal.FreeHGlobal(data); }
    }

    [Fact]
    public async Task Page_BlamesOnlyWhenItIsSlow()
    {
        var file = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        var vm = new LatencyViewModel(new CliContext { Latency = Meter() }, new Localizer(file, new CultureInfo("es-ES")), new OperationRunner());
        vm.OnShown(); await vm.Current; Assert.Equal("how", vm.Rows[0].Id); Assert.DoesNotContain(vm.Rows, r => r.Id == "fix"); // no catalog: guide only
        async Task<ToolRow> Go() { vm.Actions[0].Command.Execute(null); await vm.Current; return vm.Rows[0]; }
        trace.Calls = new[] { C(0xFFFFF80000002010, 90) }; var v = await Go(); Assert.Equal("Latency.Good", v.Title); Assert.Equal(ToolState.Good, v.StateKind); Assert.Equal("", v.Warning);
        trace.Calls = new[] { C(0xFFFFF80000002010, 1200) }; v = await Go(); Assert.Equal("Latency.Fix.network", v.Note); Assert.Equal(ToolState.Bad, v.StateKind); Assert.Equal("Latency.Once", v.Warning);
        trace.Calls = Enumerable.Repeat(C(0xFFFFF80000002010, 700), 5).ToArray(); trace.Lost = 1; v = await Go(); Assert.Equal(ToolState.Warn, v.StateKind); Assert.Equal("Latency.Lost", v.Warning);
        trace.Calls = new KeyValuePair<ulong, double>[0]; Assert.Equal("Latency.None", (await Go()).Title);
    }

    [Fact]
    public async Task Page_AppliesTheFixAfterAsking_AndUndoesIt()
    {
        var dir = Path.Combine(Path.GetTempPath(), "opticx-lat-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
        try
        {
            var reg = new FakeRegistry();
            TweakDefinition T(string id) => new TweakDefinition { Id = id, Name = new LocalizedText { Es = id, En = id }, Changes = new List<ChangeSpec> { new ChangeSpec { Registry = new RegistrySpec { Path = @"HKCU\Software\" + id, Name = "v", Kind = "dword", Applied = "1", Default = "0" } } } };
            var catalog = new Catalog(); catalog.Tweaks.AddRange(LatencyViewModel.Fix.Select(T));
            var ctx = new CliContext { Catalog = catalog, Registry = reg,
                Engine = new TweakEngine(new BackupStore(Path.Combine(dir, "m"), Path.Combine(dir, "u")), t => new ChangeFactory(reg, null, null, null).Create(t), _ => true, _ => { }) };
            ctx.Engine.Apply(catalog.Tweaks[0]); // the plan was already on: not asked again
            string asked = null; var answer = false; var changed = 0;
            var vm = new LatencyViewModel(ctx, new Localizer(Path.Combine(dir, "l.txt"), new CultureInfo("es-ES")) { Resource = k => k == "Latency.FixConfirm" ? "{0}" : null }, new OperationRunner(), q => { asked = q; return answer; }, () => changed++);
            vm.OnShown(); await vm.Current;
            ToolRow Fix() => vm.Rows.Single(r => r.Id == "fix");
            Assert.Equal(ToolState.Warn, Fix().StateKind); Assert.Equal(LatencyViewModel.GuideSteps, vm.Rows.Count(r => r.Id?.StartsWith("guide") == true));
            Fix().Actions.Single().Command.Execute(null); await vm.Current;
            Assert.DoesNotContain(LatencyViewModel.Fix[0], asked); Assert.Contains(LatencyViewModel.Fix[3], asked); Assert.Equal(0, changed); // said no: nothing changed
            answer = true; Fix().Actions.Single().Command.Execute(null); await vm.Current;
            Assert.Equal(ToolState.Good, Fix().StateKind); Assert.Equal("Latency.FixApplied", vm.Message); Assert.Equal(1, changed);
            Assert.All(catalog.Tweaks, t => Assert.Equal(TweakState.Applied, ctx.Engine.Detect(t)));
            Fix().Actions.Single().Command.Execute(null); await vm.Current; // undo
            Assert.Equal("Latency.FixUndone", vm.Message); Assert.All(catalog.Tweaks, t => Assert.NotEqual(TweakState.Applied, ctx.Engine.Detect(t)));
        }
        finally { Directory.Delete(dir, true); }
    }
}
