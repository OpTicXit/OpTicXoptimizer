using System;
using System.Collections.Generic;
using System.Linq;
using OpTicX.Engine.Overclock.Macm;

namespace OpTicX.Engine.Overclock
{
    public enum GpuSearchStop { None, Cancelled, TooHot, Unplugged, NotApplied, Unstable, UnstableBefore }

    public class GpuSearchResult
    {
        public GpuSearchStop Stop;
        public int Steps, Failed;
        public double CoreGain, MemoryGain; // percent
        public bool Kept;
        public bool Restored = true; // false: the old values could not be written back
    }

    /// <summary>Goes up the same steps as the Overclock page, but a test that knows the right answers judges each one.
    /// Keeps the values one step below the first failure, after a longer check; anything else puts back what was there.</summary>
    public class GpuSearch
    {
        public const double SlowerThan = 0.97, MinGain = 1;
        readonly GpuStepper _stepper;
        readonly IGpuBench _bench;
        readonly Func<MacmGpu> _read;
        readonly Func<GpuSearchStop> _check;
        public TimeSpan Warm = TimeSpan.FromSeconds(30), Step = TimeSpan.FromSeconds(12), Soak = TimeSpan.FromSeconds(90);

        public GpuSearch(GpuStepper stepper, IGpuBench bench, Func<MacmGpu> read, Func<GpuSearchStop> check) { _stepper = stepper; _bench = bench; _read = read; _check = check; }

        public GpuSearchResult Run(bool laptop, StartupApply startup, Action<StepProposal> progress = null)
        {
            var res = new GpuSearchResult();
            var g = _read();
            if (g == null) { res.Stop = GpuSearchStop.NotApplied; return res; }
            var start = _stepper.Checkpoint(g);
            try
            {
                progress?.Invoke(null);
                var before = _bench.Run(Warm, Stopping); // the first minutes are faster: warm up, then measure
                if (!before.Bad) before = _bench.Run(Step, Stopping);
                if (Stopping()) return Undo(res, start, _check());
                if (before.Bad) return Undo(res, start, GpuSearchStop.UnstableBefore);
                double core = before.Core, mem = before.Memory;

                StepProposal p;
                while ((g = _read()) != null && (p = _stepper.Next(g, laptop, false)) != null)
                {
                    if (Stopping()) return Undo(res, start, _check());
                    progress?.Invoke(p);
                    if (_stepper.ApplyNext(g, laptop, false, startup) != MacmApplyResult.Applied) return Undo(res, start, GpuSearchStop.NotApplied);
                    res.Steps++;
                    var run = _bench.Run(Step, Stopping);
                    if (Stopping()) return Undo(res, start, _check());
                    var crashed = _stepper.CheckCrashes(new[] { g });
                    // Memory that corrects its own errors does not fail: it gets slower. So slower also counts as too far.
                    var slower = p.Kind == StepKind.CoreClock ? run.Core < core * SlowerThan : p.Kind == StepKind.MemoryClock && run.Memory < mem * SlowerThan;
                    if (!run.Bad && crashed.Count == 0 && !slower)
                    {
                        _stepper.MarkStable(g.GpuId);
                        core = Math.Max(core, run.Core); mem = Math.Max(mem, run.Memory);
                        continue;
                    }
                    res.Failed++;
                    if ((crashed.Count > 0 ? crashed[0].Value : _stepper.MarkFailed(g)) != MacmApplyResult.Applied) return Undo(res, start, GpuSearchStop.NotApplied);
                    // One step of margin below a real failure: a short test misses what a long match finds.
                    if (run.Bad || crashed.Count > 0) Margin(g, p.Kind, start);
                    if (run.Lost) _bench.Reopen();
                }
                if (g == null) return Undo(res, start, GpuSearchStop.NotApplied);
                if (!_stepper.HasNew(g.GpuId, start)) return res; // nothing held: the failed steps already went back

                for (var tries = 0; ; tries++)
                {
                    progress?.Invoke(null);
                    var run = _bench.Run(Soak, Stopping);
                    if (Stopping()) return Undo(res, start, _check());
                    if (!run.Bad)
                    {
                        res.CoreGain = (run.Core / before.Core - 1) * 100; res.MemoryGain = (run.Memory / before.Memory - 1) * 100;
                        if (Math.Max(res.CoreGain, res.MemoryGain) < MinGain) return Undo(res, start, GpuSearchStop.None);
                        res.Kept = true; return res;
                    }
                    res.Failed++;
                    if (run.Lost) _bench.Reopen();
                    // Both calls on purpose: the test cannot tell which of the two was too high.
                    if (tries == 2 || !(Margin(g, StepKind.CoreClock, start) | Margin(g, StepKind.MemoryClock, start))) return Undo(res, start, GpuSearchStop.Unstable);
                }
            }
            catch
            {
                _stepper.GoBack(_read() ?? g, start);
                throw;
            }
        }

        bool Stopping() => _check() != GpuSearchStop.None;
        bool Margin(MacmGpu g, StepKind kind, GpuCheckpoint since) => _stepper.BackOff(g, kind, since) == MacmApplyResult.Applied;

        GpuSearchResult Undo(GpuSearchResult r, GpuCheckpoint start, GpuSearchStop why)
        {
            r.Stop = why; r.Kept = false;
            var g = _read();
            r.Restored = g != null && _stepper.GoBack(g, start) == MacmApplyResult.Applied;
            return r;
        }
    }
}
