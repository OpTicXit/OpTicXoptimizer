using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpTicX.Engine.Overclock;
using OpTicX.Engine.Overclock.Macm;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class GpuUndervoltTests : IDisposable
    {
        readonly string dir = Path.Combine(Path.GetTempPath(), "opticx-uv-" + Guid.NewGuid().ToString("N"));
        readonly List<string> log = new List<string>(), locks = new List<string>();
        FakeMacmView view; FakeSilicon chip; MacmClient macm; GpuStepper stepper; UndervoltStop stop;
        public GpuUndervoltTests() { Directory.CreateDirectory(dir); New(); }
        public void Dispose() { try { Directory.Delete(dir, true); } catch (IOException) { } }

        void New(bool mhzMove = true)
        {
            view = FakeMacmView.WithCurve(true, mhzMove); chip = new FakeSilicon(view); macm = new MacmClient(() => view, _ => { }, null); stop = UndervoltStop.None;
            stepper = new GpuStepper(macm, null, Path.Combine(dir, "s.yml"), log.Add, () => DateTime.UtcNow, d => Directory.CreateDirectory(d));
        }
        MacmGpu Read(bool again) { var ok = again && macm.RefreshCurve(TimeSpan.FromSeconds(1)); var s = macm.Read(); stepper.SettleCurves(s, ok, _ => 2100000); return s.Gpus[0]; }
        UndervoltResult Go() => new GpuUndervolt(stepper, () => chip, Read, chip.Sample, () => stop, log.Add, _ => { }) { LetGo = () => locks.Add("free"), HoldAgain = () => locks.Add("held") }.Run();
        int Uv(MacmGpu g) => g.Curve[Array.FindIndex(GpuCurve.Now(g.Curve), k => k == GpuCurve.Now(g.Curve).Max())].Uv;

        [Theory, InlineData(true, 60), InlineData(false, 60), InlineData(true, 150), InlineData(false, 210)]
        public void Finds_the_least_voltage_of_this_chip_and_leaves_a_margin(bool mhzMove, int headroom)
        {
            New(mhzMove); chip.Headroom = headroom; var r = Go();
            Assert.True(r.Kept, r.Stop + " " + string.Join("\n", log)); Assert.Equal(900000, r.FromUv); Assert.Equal(1740000, r.Khz);
            var g = Read(true); var f = GpuCurve.Factory(g.Curve); var least = Enumerable.Range(0, 127).First(i => 1740000 - f[i] <= headroom * 1000);
            Assert.Equal(g.Curve[least + GpuUndervolt.Margin].Uv, r.ToUv); Assert.Equal(r.ToUv, Uv(g)); Assert.Equal(1740000, GpuCurve.Now(g.Curve).Max());
            Assert.True(r.After.PowerW < r.Before.PowerW && r.After.TempC < r.Before.TempC); Assert.Equal(r.Before.Work, r.After.Work); Assert.True(chip.Closed); Assert.Equal(new[] { "free" }, locks);
        }

        [Fact]
        public void Never_goes_past_the_most_it_may_try()
        {
            chip.Headroom = 900; var r = Go(); var g = Read(true); Assert.True(r.Kept); Assert.Equal(0, r.Failed);
            Assert.True(g.Curve.Max(p => p.OffsetKhz) <= GpuUndervolt.MaxOffsetKhz); Assert.True(chip.LowestUv >= GpuUndervolt.LowestUv);
        }

        [Fact]
        public void A_long_test_that_fails_goes_up_until_it_holds()
        {
            chip.Headroom = 150; chip.SoakHeadroom = 60; var r = Go(); Assert.True(r.Kept); var g = Read(true);
            Assert.True(1740000 - GpuCurve.Factory(g.Curve)[g.Curve.ToList().FindIndex(p => p.Uv == r.ToUv)] <= 60000); Assert.True(r.ToUv < r.FromUv);
            New(); chip.SoakHeadroom = 0; r = Go(); Assert.False(r.Kept); Assert.Equal(UndervoltStop.Unstable, r.Stop); Assert.False(Read(true).CurveOn);
        }

        [Fact]
        public void A_card_that_only_gets_slower_counts_as_short_of_voltage_and_a_lost_driver_is_opened_again()
        {
            chip.Headroom = 60; var plain = Go().ToUv; New(); chip.Headroom = 60; chip.StretchesInstead = true; Assert.Equal(plain, Go().ToUv);
            New(); chip.Headroom = 60; chip.Lost = true; Assert.Equal(plain, Go().ToUv); Assert.True(chip.Reopened > 0);
        }

        [Fact]
        public void Without_room_or_without_a_difference_everything_goes_back()
        {
            view.SetEntry(0, MacmLayout.MemoryBoost, 100000); chip.Headroom = 0; var r = Go();
            Assert.False(r.Kept); Assert.Equal(UndervoltStop.None, r.Stop); Assert.False(Read(true).CurveOn); Assert.Equal(100000, Read(false).MemoryBoost.Value); Assert.Equal(new[] { "free", "held" }, locks);
        }

        [Theory, InlineData(1), InlineData(2), InlineData(4), InlineData(9)]
        public void Stopping_at_any_moment_puts_back_the_curve_and_the_clocks_that_were_there(int run)
        {
            var mine = Enumerable.Repeat(-30000, 127).ToArray(); macm.Apply(0, new GpuSettings { Curve = mine, Values = { { "MemoryBoost", 50000 } } }, TimeSpan.FromSeconds(1));
            chip.OnRun = n => { if (n == run) stop = UndervoltStop.Cancelled; }; var r = Go();
            Assert.Equal(UndervoltStop.Cancelled, r.Stop); Assert.True(r.Restored); Assert.False(r.Kept); Assert.True(Read(false).CurveOn);
            Assert.Equal(mine, Read(false).Curve.Select(p => p.OffsetKhz)); Assert.Equal(50000, Read(false).MemoryBoost.Value); Assert.Equal("held", locks.Last());
        }

        [Fact]
        public void Too_hot_blind_deaf_or_already_failing_changes_nothing()
        {
            chip.Heat = 99; Assert.Equal(UndervoltStop.TooHot, Go().Stop); Assert.False(Read(true).CurveOn);
            New(); chip.Blind = true; Assert.Equal(UndervoltStop.NoReading, Go().Stop); Assert.False(Read(true).CurveOn);
            New(); chip.IgnoresCurve = true; Assert.Equal(UndervoltStop.NotFollowed, Go().Stop); Assert.False(Read(true).CurveOn);
            New(); chip.Headroom = -1; Assert.Equal(UndervoltStop.UnstableBefore, Go().Stop); Assert.False(Read(true).CurveOn);
            New(); view.SetEntry(0, 0, 0x800); Assert.Equal(UndervoltStop.NoCurve, Go().Stop);
        }

        [Fact]
        public void A_voltage_that_hung_the_pc_is_not_tried_again()
        {
            chip.OnRun = n => { if (n == 4) throw new OutOfMemoryException("the PC dies here"); };
            var file = Path.Combine(dir, "s.yml"); string dying = null; var beat = chip.OnRun; chip.OnRun = n => { if (n == 4) dying = File.ReadAllText(file); beat(n); };
            Assert.Throws<OutOfMemoryException>(() => Go()); Assert.False(Read(true).CurveOn); // an error on the way also puts everything back
            File.WriteAllText(file, dying); New(); var hung = stepper.State(Read(false).GpuId).UndervoltTrying.Value;
            var r = Go(); Assert.True(r.Kept); Assert.True(chip.LowestUv > hung); Assert.True(r.ToUv > hung);
        }
    }
}
