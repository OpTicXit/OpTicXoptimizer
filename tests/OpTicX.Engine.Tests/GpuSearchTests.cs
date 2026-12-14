using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpTicX.Engine.Analysis;
using OpTicX.Engine.Overclock;
using OpTicX.Engine.Overclock.Macm;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class GpuSearchTests : IDisposable
    {
        const int CoreCur = 47, MemCur = 51;
        class Calm : IStabilityEvents { public bool CrashSince(DateTime utc) => false; }
        readonly string _dir = Path.Combine(Path.GetTempPath(), "opticx-gs-" + Guid.NewGuid().ToString("N"));
        readonly FakeMacmView v = FakeMacmView.Valid();
        readonly GpuStepper stepper;
        readonly MacmClient macm;
        readonly Bench bench;
        GpuSearchStop stop;

        // A card that miscalculates from CoreBreaks on, whose memory slows down from MemSlows on, and speeds up with its clocks otherwise.
        class Bench : IGpuBench
        {
            public Func<MacmGpu> Card; public int CoreBreaks = int.MaxValue, MemSlows = int.MaxValue, SoakBreaks = int.MaxValue, Runs, Reopened; public double Scale = 0.001; public bool Lost; public Action OnRun;
            public GpuRun Run(TimeSpan t, Func<bool> s)
            {
                Runs++; OnRun?.Invoke();
                int c = Card().CoreBoost.Value / 1000, m = Card().MemoryBoost.Value / 1000;
                if (c >= CoreBreaks || (t.TotalSeconds > 60 && c >= SoakBreaks)) return new GpuRun { Error = !Lost, Lost = Lost };
                return new GpuRun { Core = 100 * (1 + c * Scale), Memory = m >= MemSlows ? 90 : 100 * (1 + m * Scale) };
            }
            public void Reopen() => Reopened++;
        }

        public GpuSearchTests()
        {
            Directory.CreateDirectory(_dir);
            v.AfterWrite = (o, val) => { if (o == MacmLayout.OffCommand && val == MacmLayout.FlushCommand) v.SetHeader(MacmLayout.OffCommand, 0); };
            macm = new MacmClient(() => v, null, _ => { });
            stepper = new GpuStepper(macm, new Calm(), Path.Combine(_dir, "s.yml"), null, () => DateTime.UtcNow, _ => { }) { Thermal = () => ThermalState.Cold };
            stepper.RefreshLimits();
            bench = new Bench { Card = Card };
        }
        public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

        MacmGpu Card() => macm.Read().Gpus[0];
        GpuSearchResult Go() => new GpuSearch(stepper, bench, Card, () => stop).Run(true, StartupApply.Off);
        int Core => Card().CoreBoost.Value; int Mem => Card().MemoryBoost.Value;

        [Fact] public void Keeps_one_step_below_the_first_wrong_answer()
        {
            bench.CoreBreaks = 60; // MHz
            var r = Go();
            Assert.True(r.Kept); Assert.Equal(GpuSearchStop.None, r.Stop);
            Assert.Equal(30000, Core); // 60 failed, 45 passed, 30 is the margin
            Assert.True(Mem > 0 && r.MemoryGain > 1);
        }

        [Fact] public void Memory_that_gets_slower_goes_back_to_the_last_good_step()
        {
            bench.MemSlows = 100;
            Assert.True(Go().Kept);
            Assert.Equal(75000, Mem);
        }

        [Fact] public void Never_goes_past_the_limit_of_this_pc()
        {
            Assert.True(Go().Kept);
            Assert.Equal(150000, Core); Assert.True(Mem <= 800000);
        }

        [Theory, InlineData(GpuSearchStop.Cancelled), InlineData(GpuSearchStop.TooHot), InlineData(GpuSearchStop.Unplugged)]
        public void Stopping_puts_everything_back(GpuSearchStop why)
        {
            bench.OnRun = () => { if (bench.Runs == 6) stop = why; };
            var r = Go();
            Assert.Equal(why, r.Stop); Assert.True(r.Restored); Assert.False(r.Kept);
            Assert.Equal(0, Core); Assert.Equal(0, Mem); Assert.Empty(stepper.State(Card().GpuId).Steps);
        }

        [Fact] public void Failing_the_long_check_steps_down_and_then_gives_up()
        {
            bench.SoakBreaks = 130;
            Assert.True(Go().Kept); Assert.Equal(120000, Core);
            stepper.RestoreFactory(Card());
        }

        [Fact] public void A_card_that_never_holds_the_long_check_ends_as_it_was()
        {
            bench.SoakBreaks = 0;
            var r = Go();
            Assert.Equal(GpuSearchStop.Unstable, r.Stop); Assert.Equal(0, Core); Assert.Equal(0, Mem);
        }

        [Fact] public void No_gain_changes_nothing()
        {
            bench.Scale = 0;
            var r = Go();
            Assert.False(r.Kept); Assert.Equal(GpuSearchStop.None, r.Stop); Assert.Equal(0, Core);
        }

        [Fact] public void A_driver_reset_opens_the_card_again() { bench.CoreBreaks = 45; bench.Lost = true; Assert.True(Go().Kept); Assert.Equal(1, bench.Reopened); Assert.Equal(15000, Core); }

        [Fact] public void An_error_in_the_test_itself_puts_the_values_back()
        {
            bench.OnRun = () => { if (bench.Runs == 5) throw new InvalidOperationException("x"); };
            Assert.Throws<InvalidOperationException>(() => Go());
            Assert.Equal(0, Core);
        }

        // Windows' software device: the real shaders, no graphics card touched.
        [Fact] public void Compute_load_gives_the_same_answers_every_time()
        {
            using (var c = new ComputeLoad(null, 4))
            {
                var r = c.Run(TimeSpan.FromMilliseconds(1), null);
                Assert.False(r.Bad); Assert.True(r.Core > 0 && r.Memory > 0);
                c.Reopen();
                Assert.False(c.Run(TimeSpan.FromMilliseconds(1), null).Bad);
            }
            Assert.Throws<InvalidOperationException>(() => new ComputeLoad("VEN_0000&DEV_0000"));
        }

        [Fact] public void Compute_load_on_the_real_card()
        {
            var id = Environment.GetEnvironmentVariable("OPTICX_GPU_TEST"); if (id == null) return;
            using (var c = new ComputeLoad(id)) for (var i = 0; i < 3; i++) { var r = c.Run(TimeSpan.FromSeconds(2), null); File.AppendAllText(Environment.GetEnvironmentVariable("OPTICX_GPU_OUT"), r.Core + " " + r.Memory + " " + r.Bad + "\r\n"); }
        }
    }
}
