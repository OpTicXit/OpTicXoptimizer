using System;
using System.Linq;
using OpTicX.Engine.Overclock;
using OpTicX.Engine.Overclock.Macm;

namespace OpTicX.Engine.Tests.Fakes
{
    /// <summary>A graphics card with a chip of its own behind Afterburner's block: it runs at the first point that gives the clock its power allows, heats with the voltage and miscalculates when that is short.</summary>
    public class FakeSilicon : IGpuBench, IDisposable
    {
        readonly FakeMacmView view; readonly int[] factory, uv;
        /// <summary>MHz the power budget allows; how far over the factory curve the chip holds; the same for long runs.</summary>
        public int PowerMhz = 1740, Headroom = 150, SoakHeadroom = int.MaxValue;
        public bool Lost, IgnoresCurve, Blind, StretchesInstead, Closed; public double Heat = 60; public int Runs, Reopened, LowestUv = int.MaxValue; public Action<int> OnRun;
        public FakeSilicon(FakeMacmView view) { this.view = view; factory = Enumerable.Range(0, 127).Select(i => view.GetEntry(0, MacmLayout.CurvePoints + 3 * i + 1)).ToArray(); uv = Enumerable.Range(0, 127).Select(i => view.GetEntry(0, MacmLayout.CurvePoints + 3 * i)).ToArray(); }

        int At(out int khz)
        {
            var on = !IgnoresCurve && (view.GetEntry(0, 0) & MacmLayout.FlagCurveOn) != 0;
            var now = factory.Select((f, i) => f + (on ? view.GetEntry(0, MacmLayout.CurvePoints + 3 * i + 2) : view.GetEntry(0, MacmLayout.CoreBoost))).ToArray();
            var top = now.Max(); var want = IgnoresCurve && (view.GetEntry(0, 0) & MacmLayout.FlagCurveOn) != 0 ? top : Math.Min(top, PowerMhz * 1000);
            var p = Array.FindIndex(now, k => k >= want); khz = now[p]; return p;
        }

        public GpuRun Run(TimeSpan time, Func<bool> stop)
        {
            OnRun?.Invoke(++Runs); var p = At(out var khz); LowestUv = Math.Min(LowestUv, uv[p]);
            var over = khz - factory[p] - Math.Min(Headroom, time.TotalSeconds > 100 ? SoakHeadroom : Headroom) * 1000;
            if (over > 0 && !StretchesInstead) return new GpuRun { Error = !Lost, Lost = Lost };
            return new GpuRun { Core = khz / 1000.0 * (over > 0 ? 0.9 : 1), Memory = 100 };
        }
        public void Reopen() => Reopened++;
        public void Dispose() => Closed = true;

        public GpuSample Sample()
        {
            var p = At(out var khz); double v = uv[p] / 1000000.0, w = khz / 1000000.0 * v * v * 60;
            return Blind ? new GpuSample() : new GpuSample { Mhz = khz / 1000.0, PowerW = w, TempC = Heat + w * 0.2, HeldBackBy = 4 };
        }
    }
}
