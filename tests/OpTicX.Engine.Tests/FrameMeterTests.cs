using System;
using System.Collections.Generic;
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

public class FrameMeterTests : IDisposable
{
    const int Game = 4242;
    readonly string dir = Path.Combine(Path.GetTempPath(), "opticx-fps-" + Guid.NewGuid().ToString("N"));
    public void Dispose() { if (Directory.Exists(dir)) Directory.Delete(dir, true); }

    // Sends a steady game at Fps while the meter "waits" each second.
    class Fake : IFrameTrace
    {
        public Action<FrameEvent> Sink; public int Fps = 100, Lost, Stops; public FrameOrigin Origin; long now;
        public void Start(Action<FrameEvent> onFrame) => Sink = onFrame;
        public int Stop() { Sink = null; Stops++; return Lost; }
        public void Second() { for (var i = 0; i < Fps; i++) Sink?.Invoke(new FrameEvent { Pid = Game, Origin = Origin, Chain = 1, Ticks = now += 10000000 / Fps }); }
    }

    readonly Fake trace = new Fake();
    int front = Game; string name = "game"; Action eachSecond;
    FrameMeter Meter() => new FrameMeter { Trace = trace, FilePath = Path.Combine(dir, "fps.txt"), EnsureDir = d => Directory.CreateDirectory(d), Foreground = () => front, NameOf = _ => name, Beep = _ => { }, Wait = ms => { if (ms == 1000) { trace.Second(); eachSecond?.Invoke(); } } };

    static FrameRun R(double fps, double low) => new FrameRun { Fps = fps, Low = low, Jitter = 1 };
    static FrameTest Test(FrameRun[] before, FrameRun[] after) { var t = new FrameTest { Game = "game" }; t.Before.AddRange(before); t.After.AddRange(after); return t; }

    [Fact]
    public void Run_AverageAndWorstFrames()
    {
        // 1 frame of every 100 takes 50 ms, the rest 10 ms.
        long t = 0; var ticks = new List<long> { 0 };
        for (var i = 1; i <= 1000; i++) ticks.Add(t += i % 100 == 0 ? 500000 : 100000);
        ticks.Reverse(); // Windows may hand them over out of order
        var r = FrameRun.From(ticks);
        Assert.Equal(1000 / 10.4, r.Fps, 3); Assert.Equal(20, r.Low, 3); Assert.InRange(r.Jitter, 0.7, 0.9);
        Assert.Null(FrameRun.From(ticks.Take(99)));
        Assert.Equal(10.4, r.FrameMs, 3); Assert.Equal(10, r.P95, 3); Assert.Equal(10, r.P99, 3); Assert.Equal(20, r.Low01, 3);
    }

    [Fact]
    public void Run_PointOnePercentAndPercentiles()
    {
        // 2000 frames: one of 100 ms, 29 of 40 ms, the rest 10 ms.
        long t = 0; var ticks = new List<long> { 0 };
        for (var i = 1; i <= 2000; i++) ticks.Add(t += (i == 1000 ? 100 : i % 69 == 0 ? 40 : 10) * 10000L);
        var r = FrameRun.From(ticks);
        Assert.Equal(1000 / 70.0, r.Low01, 3);   // the 2 slowest frames: 100 and 40 ms
        Assert.Equal(10, r.P95, 3);
        Assert.Equal(40, r.P99, 3);              // 30 slow frames are more than the top 1 % (20)
    }

    [Fact]
    public void Load_ReadsRunsSavedBeforeTheNewMetrics()
    {
        var m = Meter();
        Directory.CreateDirectory(Path.GetDirectoryName(m.FilePath));
        File.WriteAllText(m.FilePath, "game\nbefore|2026-12-01T10:00:00.0000000|100|60|1.5");
        var run = Assert.Single(m.Load().Before);
        Assert.Equal(100, run.Fps); Assert.Equal(0, run.P99); Assert.Equal(0, run.Low01);
    }

    [Theory]
    [InlineData(100, 60, 110, 66, FrameVerdict.Better)]
    [InlineData(100, 60, 110, 60, FrameVerdict.Better)]
    [InlineData(100, 60, 102, 61, FrameVerdict.Same)]
    [InlineData(100, 60, 90, 60, FrameVerdict.Worse)]
    [InlineData(100, 60, 101, 50, FrameVerdict.Worse)]
    [InlineData(100, 60, 110, 50, FrameVerdict.Mixed)]
    public void Verdict(double fps, double low, double fps2, double low2, FrameVerdict expected) => Assert.Equal(expected, Test(new[] { R(fps, low) }, new[] { R(fps2, low2) }).Verdict);

    [Fact]
    public void Verdict_ADifferenceSmallerThanTheNoiseIsNoEffect()
    {
        var t = Test(new[] { R(95, 60), R(100, 60), R(105, 60) }, new[] { R(106, 60), R(107, 60), R(108, 60) });
        Assert.Equal(10, t.Margin(r => r.Fps), 3); Assert.Equal(FrameVerdict.Same, t.Verdict); Assert.True(t.Enough);
        Assert.Equal(FrameVerdict.Pending, Test(new[] { R(1, 1) }, new FrameRun[0]).Verdict);
    }

    [Fact]
    public void Measure_SavesAndSurvivesARestart()
    {
        var t = new FrameTest(); var m = Meter();
        Assert.Equal(FrameProblem.None, m.Measure(t, false));
        trace.Fps = 200; Assert.Equal(FrameProblem.None, m.Measure(t, true));
        var back = Meter().Load();
        Assert.Equal("game", back.Game); Assert.Equal(100, Assert.Single(back.Before).Fps, 3); Assert.Equal(200, Assert.Single(back.After).Fps, 3);
        Assert.Equal(t.Before[0].At, back.Before[0].At); Assert.Equal(FrameVerdict.Better, back.Verdict);
        File.WriteAllText(m.FilePath, "game\nbefore|x|y|z|w"); Assert.Empty(Meter().Load().Before);
    }

    [Fact]
    public void Measure_ThrowsAwayWhatIsNotReliable()
    {
        var t = new FrameTest(); var m = Meter();
        front = 0; Assert.Equal(FrameProblem.NoGame, m.Measure(t, false));
        front = System.Diagnostics.Process.GetCurrentProcess().Id; Assert.Equal(FrameProblem.NoGame, m.Measure(t, false));
        front = Game; name = "explorer"; Assert.Equal(FrameProblem.NoGame, m.Measure(t, false)); Assert.Equal(0, trace.Stops);
        name = "game"; trace.Lost = 1; Assert.Equal(FrameProblem.Lost, m.Measure(t, false));
        trace.Lost = 0; trace.Fps = 1; Assert.Equal(FrameProblem.NoFrames, m.Measure(t, false));
        trace.Fps = 100; eachSecond = () => front = 7; Assert.Equal(FrameProblem.LeftGame, m.Measure(t, false));
        // A single second away is a notification, not leaving.
        var s = 0; front = Game; eachSecond = () => front = ++s == 5 ? 7 : Game; Assert.Equal(FrameProblem.None, m.Measure(t, false));
        name = "other"; Assert.Equal(FrameProblem.OtherGame, m.Measure(t, true));
        Assert.Single(t.Before); Assert.Empty(t.After);
    }

    [Fact]
    public void Pick_TheGameAndNotTheOverlay()
    {
        FrameEvent[] F(FrameOrigin o, long chain, int n) => Enumerable.Range(0, n).Select(i => new FrameEvent { Origin = o, Chain = chain, Ticks = chain * 1000 + i }).ToArray();
        int First(params FrameEvent[][] all) => (int)(FrameMeter.Pick(all.SelectMany(x => x).ToList()).First() / 1000);
        Assert.Equal(1, First(F(FrameOrigin.Dxgi, 2, 10), F(FrameOrigin.Dxgi, 1, 100), F(FrameOrigin.Kernel, 9, 110)));
        Assert.Equal(9, First(F(FrameOrigin.Dxgi, 2, 10), F(FrameOrigin.Kernel, 9, 100))); // Vulkan with a DirectX overlay
        Assert.Empty(FrameMeter.Pick(new FrameEvent[0]));
    }

    [Theory]
    [InlineData("ca11c036-0102-4a2d-a6ad-f03cfed5d3c9", 42, 0, 0, true)]
    [InlineData("ca11c036-0102-4a2d-a6ad-f03cfed5d3c9", 42, 0x20, 0, true)]
    [InlineData("ca11c036-0102-4a2d-a6ad-f03cfed5d3c9", 42, 0, 1, false)] // DXGI_PRESENT_TEST
    [InlineData("783aca0a-790e-4d7f-8451-aa850511c6b9", 1, 0, 1, true)]
    [InlineData("802ec45a-1e99-4b83-9920-87c98277ba9d", 184, 0, 0, true)]
    [InlineData("802ec45a-1e99-4b83-9920-87c98277ba9d", 168, 0, 0, false)]
    public void Parse_ReadsTheWindowsRecord(string provider, short id, short headerFlags, int flags, bool expected)
    {
        IntPtr rec = Marshal.AllocHGlobal(112), data = Marshal.AllocHGlobal(24);
        try
        {
            Marshal.Copy(new byte[112], 0, rec, 112); Marshal.Copy(new byte[24], 0, data, 24);
            Marshal.WriteInt16(rec, 4, headerFlags); Marshal.WriteInt32(rec, 12, Game); Marshal.WriteInt64(rec, 16, 123);
            Marshal.Copy(new Guid(provider).ToByteArray(), 0, rec + 24, 16); Marshal.WriteInt16(rec, 40, id); Marshal.WriteInt16(rec, 86, 24); Marshal.WriteIntPtr(rec, 96, data);
            Marshal.WriteInt32(data, 0, 77); Marshal.WriteInt32(data, headerFlags != 0 ? 4 : 8, flags);
            Assert.Equal(expected, FrameTrace.Parse(rec, out var f));
            if (expected) { Assert.Equal(Game, f.Pid); Assert.Equal(123, f.Ticks); if (f.Origin != FrameOrigin.Kernel) Assert.Equal(77, f.Chain); }
        }
        finally { Marshal.FreeHGlobal(rec); Marshal.FreeHGlobal(data); }
    }

    [Fact]
    public async Task Page_GuidesMeasuresAndRemoves()
    {
        var ctx = new CliContext { Frames = Meter() }; var answer = false;
        var vm = new FpsViewModel(ctx, new Localizer(Path.Combine(dir, "l.txt"), new System.Globalization.CultureInfo("es-ES")), new OperationRunner(), _ => answer);
        vm.OnShown(); await vm.Current;
        Assert.Equal(3, vm.Rows.Count); Assert.Equal("Fps.Before", Assert.Single(vm.Actions).Label);
        async Task Do(string label) { vm.Actions.Single(a => a.Label == label).Command.Execute(null); await vm.Current; }
        await Do("Fps.Before"); Assert.Equal("Fps.Done", vm.Message); Assert.Equal("Fps.Verdict.Pending", vm.Rows[0].State);
        trace.Fps = 50; await Do("Fps.After");
        Assert.Equal("Fps.Verdict.Worse", vm.Rows[0].State); Assert.Equal(ToolState.Bad, vm.Rows[0].StateKind); Assert.NotEqual("", vm.Rows[0].Warning);
        Assert.StartsWith("-50", vm.Rows.Single(r => r.Id == "Fps.Average").State);
        vm.Rows.Last().Actions[0].Command.Execute(null); await vm.Current; Assert.Equal("Fps.Verdict.Pending", vm.Rows[0].State); Assert.Empty(ctx.Frames.Load().After);
        await Do("Fps.Reset"); Assert.Equal("verdict", vm.Rows[0].Id);
        answer = true; await Do("Fps.Reset"); Assert.Equal("how1", vm.Rows[0].Id); Assert.Empty(ctx.Frames.Load().Before);
        trace.Fps = 1; await Do("Fps.Before"); Assert.Equal("Fps.Problem.NoFrames", vm.Message);
    }

    class OneScreen : OpTicX.Engine.Overclock.IDisplayModes
    {
        public int Hz;
        public IReadOnlyList<OpTicX.Engine.Overclock.DisplayInfo> List() => new[] { new OpTicX.Engine.Overclock.DisplayInfo { Device = "d", Hz = Hz } };
        public string SetHz(string device, int hz, bool save) => throw new InvalidOperationException("the FPS page only reads");
    }

    [Theory]
    [InlineData(60, "Fps.Hz.State.Steady")]
    [InlineData(144, "Fps.Hz.State.Below")]
    public async Task Page_ComparesTheLastRunWithTheScreenHz(int hz, string expected)
    {
        var ctx = new CliContext { Frames = Meter(), Displays = new OneScreen { Hz = hz } };
        var vm = new FpsViewModel(ctx, new Localizer(Path.Combine(dir, "l.txt"), new System.Globalization.CultureInfo("es-ES")), new OperationRunner(), _ => true);
        vm.OnShown(); await vm.Current;
        vm.Actions.Single(a => a.Label == "Fps.Before").Command.Execute(null); await vm.Current;
        Assert.Equal(expected, vm.Rows.Single(r => r.Id == "hz").State);
    }
}
