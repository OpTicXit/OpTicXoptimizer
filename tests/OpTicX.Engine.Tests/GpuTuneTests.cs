using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpTicX.Engine.Overclock;
using OpTicX.Engine.Overclock.Macm;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class GpuTuneTests : IDisposable
    {
        class Calm : IStabilityEvents { public bool CrashSince(DateTime utc) => false; }
        readonly string dir = Path.Combine(Path.GetTempPath(), "opticx-tune-" + Guid.NewGuid().ToString("N"));
        readonly FakeMacmView view = FakeMacmView.WithCurve();
        readonly MacmClient macm;
        readonly GpuStepper stepper;
        public GpuTuneTests() { Directory.CreateDirectory(dir); macm = new MacmClient(() => view, null, _ => { }); stepper = new GpuStepper(macm, new Calm(), Path.Combine(dir, "s.yml"), null, () => DateTime.UtcNow, d => Directory.CreateDirectory(d)); }
        public void Dispose() { try { Directory.Delete(dir, true); } catch (IOException) { } }
        MacmGpu Card => macm.Read().Gpus[0];

        [Fact]
        public void Curve_never_goes_down()
        {
            var t = new[] { 1000, 1100, 1200, 1300 };
            Assert.Equal(new[] { 1000, 1250, 1250, 1300 }, GpuCurve.Move(t, 1, 1250)); Assert.Equal(new[] { 1000, 1050, 1050, 1300 }, GpuCurve.Move(t, 2, 1050));
            Assert.Equal(new[] { 1000, 1100, 1100, 1100 }, GpuCurve.Flatten(t, 1));
        }

        [Fact]
        public void Thermal_limit_is_never_raised_and_the_curve_excludes_the_core_offset()
        {
            Assert.Equal(MacmApplyResult.OutOfRange, stepper.ApplyCustom(Card, new GpuSettings { Values = { { "ThermalLimit", 88 } } }));
            var before = view.Data.ToArray();
            Assert.Equal(MacmApplyResult.NotAvailable, stepper.ApplyCustom(Card, new GpuSettings { Values = { { "CoreBoost", 15000 } }, Curve = new int[127] }));
            Assert.Equal(MacmApplyResult.OutOfRange, stepper.ApplyCustom(Card, new GpuSettings { Curve = Enumerable.Repeat(2000000, 127).ToArray() }));
            Assert.Equal(MacmApplyResult.NotAvailable, stepper.ApplyCustom(Card, new GpuSettings { Curve = new int[50] }));
            Assert.Equal(before, view.Data);
        }

        [Fact]
        public void Factory_and_my_values_take_the_curve_and_the_fan_back()
        {
            var s = new GpuSettings { Curve = Enumerable.Repeat(30000, 127).ToArray(), Fan = 80, Values = { { "MemoryBoost", 100000 } } };
            Assert.Equal(MacmApplyResult.Applied, stepper.ApplyCustom(Card, s)); Assert.True(Card.CurveOn); Assert.False(Card.FanAuto);
            Assert.Equal(MacmApplyResult.Applied, stepper.RestoreMine(Card)); Assert.False(Card.CurveOn); Assert.True(Card.FanAuto); Assert.Equal(0, Card.MemoryBoost.Value);
            stepper.ApplyCustom(Card, s); Assert.Equal(MacmApplyResult.Applied, stepper.RestoreFactory(Card)); Assert.False(Card.CurveOn); Assert.True(Card.FanAuto);
        }

        [Fact]
        public void No_answer_from_afterburner_puts_every_field_back()
        {
            view.AfterWrite = null; var before = view.Data.ToArray();
            Assert.Equal(MacmApplyResult.Timeout, macm.Apply(0, new GpuSettings { Curve = Enumerable.Repeat(30000, 127).ToArray(), Fan = 80 }, TimeSpan.FromSeconds(1)));
            BitConverter.GetBytes(MacmLayout.FlushCommand).CopyTo(before, MacmLayout.OffCommand); Assert.Equal(before, view.Data);
        }

        [Fact]
        public void Unknown_refresh_command_is_not_left_behind()
        {
            Assert.True(macm.RefreshCurve(TimeSpan.FromMilliseconds(300))); view.AfterWrite = null; Assert.False(macm.RefreshCurve(TimeSpan.FromMilliseconds(300)));
            Assert.Equal(0, BitConverter.ToInt32(view.Data, MacmLayout.OffCommand));
        }

        [Theory, InlineData(true, true), InlineData(true, false), InlineData(false, true), InlineData(false, false)]
        public void The_mhz_of_a_curve_are_worked_out_whatever_afterburner_gives(bool mhzMove, bool seen)
        {
            // As read from a real RTX 3050: flat at 1530 MHz while the points still say the factory MHz.
            var v = FakeMacmView.WithCurve(true, mhzMove); var m = new MacmClient(() => v, _ => { }, null); var s = new GpuStepper(m, null, Path.Combine(dir, "settle.yml"), null, () => DateTime.UtcNow, d => Directory.CreateDirectory(d));
            int? Top(string id) => 2100000; MacmGpu Read(bool again) { var ok = again && m.RefreshCurve(TimeSpan.FromSeconds(1)); var x = m.Read(); s.SettleCurves(x, ok, Top); return x.Gpus[0]; }
            var factory = m.Read().Gpus[0].Curve.Select(p => p.Khz).ToArray(); if (seen) Read(true);
            var target = GpuCurve.Flatten(GpuCurve.Move(factory, 49, 1530000), 49); m.Apply(0, new GpuSettings { Curve = GpuCurve.Offsets(factory, target, -1000000, 1000000) }, TimeSpan.FromSeconds(1));
            if (seen) Assert.Equal(target, GpuCurve.Now(Read(false).Curve)); // not even read again
            var g = Read(true); Assert.Equal(target, GpuCurve.Now(g.Curve)); Assert.Equal(factory, GpuCurve.Factory(g.Curve));
        }

        [Fact]
        public void Fan_curve_goes_full_when_hot_and_gives_up_without_temperature()
        {
            double? t = 60; var fan = new GpuFanCurve(macm, _ => t, Path.Combine(dir, "fan.txt"), null, null);
            Assert.True(fan.Start(Card.GpuId)); Assert.Equal(45, Card.Fan.Value);
            t = 58; fan.Tick(); Assert.Equal(45, Card.Fan.Value); // a couple of degrees do not move it
            t = 90; fan.Tick(); Assert.Equal(100, Card.Fan.Value);
            fan.Pause(); Assert.True(Card.FanAuto); Assert.True(new GpuFanCurve(macm, _ => t, Path.Combine(dir, "fan.txt"), null, null).Running); // goes on the next time
            fan.Tick(); Assert.False(Card.FanAuto);
            t = null; for (var i = 0; i < 3; i++) fan.Tick();
            Assert.True(fan.Failed); Assert.False(fan.Running); Assert.True(Card.FanAuto);
        }

        // The app ended by force: nobody paused the curve, and the fan was held at its last speed.
        [Fact]
        public void The_fan_goes_back_to_the_card_when_the_app_is_ended_by_force()
        {
            var file = Path.Combine(dir, "guard.txt"); var guards = 0; double? t = 60;
            var fan = new GpuFanCurve(macm, _ => t, file, null, null) { Guard = () => guards++ };
            Assert.Equal(0, guards);
            fan.Start(Card.GpuId); t = 80; fan.Tick();
            Assert.Equal(1, guards); Assert.False(Card.FanAuto);
            OpTicX.Engine.Engine.Cli.GiveFanBack(macm, file, _ => { });
            Assert.True(Card.FanAuto);
            Assert.True(new GpuFanCurve(macm, _ => t, file, null, null).Running); // still on for the next time
            Assert.True(OpTicX.Engine.Engine.Cli.ValidateArgs(new[] { "--fan-guard", "12" })); Assert.False(OpTicX.Engine.Engine.Cli.ValidateArgs(new[] { "--fan-guard" }));
        }

        [Fact]
        public void A_guard_that_does_not_start_leaves_the_curve_working()
        {
            var fan = new GpuFanCurve(macm, _ => 60, Path.Combine(dir, "g2.txt"), null, null) { Guard = () => throw new IOException("blocked") };
            Assert.True(fan.Start(Card.GpuId)); Assert.Equal(45, Card.Fan.Value);
        }

        [Fact]
        public void Presets_are_kept_per_card_up_to_ten()
        {
            var file = Path.Combine(dir, "p.yml"); var p = new GpuPresets(file, null, null);
            for (var i = 0; i < 10; i++) Assert.True(p.Save(new GpuPreset { GpuId = "A", Name = "n" + i, Values = { { "CoreBoost", i } }, Curve = i == 0 ? new List<int> { 1, 2 } : null }));
            Assert.False(p.Save(new GpuPreset { GpuId = "A", Name = "more" })); Assert.True(p.Save(new GpuPreset { GpuId = "A", Name = "N3" })); Assert.True(p.Save(new GpuPreset { GpuId = "B", Name = "more" }));
            var again = new GpuPresets(file, null, null); Assert.Equal(10, again.For("A").Count); Assert.Equal(new[] { 1, 2 }, again.For("A")[0].Curve); Assert.Null(again.For("A")[1].Curve);
        }

        class Clocks : IGpuClocks
        {
            public List<string> Calls = new List<string>(); public string Error;
            string Did(string s) { Calls.Add(s); return Error; }
            public GpuClockRange Read(string id) => new GpuClockRange { CoreMin = 210, CoreMax = 2100, MemoryMax = 6000, PowerNow = 170, PowerMin = 100, PowerMax = 200, PowerDefault = 170 };
            public string LockCore(string id, int min, int max) => Did(min + "-" + max); public string FreeCore(string id) => Did("free"); public string LockMemory(string id, int mhz) => Did("m" + mhz); public string FreeMemory(string id) => Did("mfree"); public string SetPower(string id, int w) => Did("w" + w);
        }

        [Fact]
        public void Held_clocks_are_remembered_until_the_pc_restarts()
        {
            var c = new Clocks(); var boot = DateTime.UtcNow.AddHours(-1); var file = Path.Combine(dir, "l.txt"); GpuLocks New() => new GpuLocks(c, file, () => boot, null, null); var r = c.Read("A");
            Assert.Null(New().Apply("A", r, new Dictionary<string, int> { { GpuLocks.CoreMax, 1800 }, { GpuLocks.Memory, 1 }, { GpuLocks.Power, 999 } })); Assert.Equal(new[] { "210-1800", "m6000", "w200" }, c.Calls);
            Assert.Equal(1800, New().Now("A", r)[GpuLocks.CoreMax]); Assert.Equal(2100, New().Now("B", r)[GpuLocks.CoreMax]);
            boot = DateTime.UtcNow.AddMinutes(1); Assert.Equal(2100, New().Now("A", r)[GpuLocks.CoreMax]); boot = DateTime.UtcNow.AddHours(-1);
            c.Calls.Clear(); Assert.Null(New().Reset("A", r)); Assert.Equal(new[] { "free", "mfree" }, c.Calls); Assert.Equal(2100, New().Now("A", r)[GpuLocks.CoreMax]);
            c.Calls.Clear(); New().Reset("A", r); Assert.Empty(c.Calls);
            c.Error = "no"; Assert.Equal("no", New().Apply("A", r, new Dictionary<string, int> { { GpuLocks.CoreMin, 900 } })); Assert.Equal(210, New().Now("A", r)[GpuLocks.CoreMin]);
        }

        [Fact]
        public void Other_vendors_get_no_nvidia_clocks() => Assert.Null(new NvidiaClocks().Read("VEN_8086&DEV_46A3&SUBSYS_0&REV_0C&BUS_0&DEV_2&FN_0"));
    }
}
