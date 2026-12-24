using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using OpTicX.Engine.Analysis;
using OpTicX.Engine.Overclock.Macm;

namespace OpTicX.Engine.Overclock
{
    public enum UndervoltStop { None, Cancelled, TooHot, Unplugged, NotApplied, NotFollowed, Unstable, UnstableBefore, NoCurve, NoReading }
    public enum UndervoltPhase { Warm, Measure, Try, Bursts, Soak }

    /// <summary>The card at one moment, or the middle of many. Null = this card does not tell.</summary>
    /// <summary>Whether the driver still has a saved undervolt: it goes with every restart and with some driver changes.</summary>
    public static class UndervoltCheck
    {
        const int Step = 15000; // the card rounds to its own steps, in kHz

        /// <summary>Null = cannot be told.</summary>
        public static bool? IsOn(IReadOnlyList<int> driver, IReadOnlyList<int> saved)
        {
            if (driver == null || saved == null || driver.Count < saved.Count) return null;
            int asked = 0, there = 0;
            for (var i = 0; i < saved.Count; i++) if (Math.Abs(saved[i]) > Step) { asked++; if (Math.Abs(driver[i] - saved[i]) <= Step) there++; }
            return asked == 0 ? (bool?)null : there >= asked * 0.9;
        }

        /// <summary>No point of the curve is moved.</summary>
        public static bool Factory(IReadOnlyList<int> driver) => driver != null && driver.All(d => Math.Abs(d) <= Step);
    }

    public class GpuSample { public double? Mhz, Mv, TempC, PowerW; public ulong? HeldBackBy; /* work done per second */ public double Work; }

    public class UndervoltResult
    {
        public UndervoltStop Stop;
        public GpuSample Before, After;
        /// <summary>Voltage the curve needs for the clock, before and now (µV), and that clock.</summary>
        public int FromUv, ToUv, Khz;
        public int Tried, Failed;
        public bool Kept;
        public bool Restored = true; // false: the old values could not be written back
        public GpuSettings Settings; // what was kept
    }

    /// <summary>Finds how little voltage this very card needs for the clock it holds under load. Measures it at factory values, lowers the voltage point by point while a test that knows
    /// the right answers judges each one, and keeps the result only with a margin, after sudden load changes and a long run, and if it really is cooler. Never asks for more voltage or more clock than the card used.</summary>
    public class GpuUndervolt
    {
        public const double SlowerThan = 0.97;
        public const int LowestUv = 650000, MaxOffsetKhz = 250000, Coarse = 4, Margin = 2; // points of 6.25 mV
        readonly GpuStepper _stepper;
        readonly Func<IGpuBench> _open;
        readonly Func<bool, MacmGpu> _read;
        readonly Func<GpuSample> _sample;
        readonly Func<UndervoltStop> _check;
        readonly Action<string> _log;
        readonly Action<int> _sleep;
        public TimeSpan Warm = TimeSpan.FromSeconds(90), Base = TimeSpan.FromSeconds(30), Step = TimeSpan.FromSeconds(20), Burst = TimeSpan.FromSeconds(3), Soak = TimeSpan.FromSeconds(180);
        /// <summary>Clocks held outside the curve: let go while measuring, and held again if nothing is kept.</summary>
        public Action LetGo, HoldAgain;
        volatile bool _hot;

        /// <param name="read">The card with the MHz of its curve worked out; true = Afterburner reads the curve again first.</param>
        public GpuUndervolt(GpuStepper stepper, Func<IGpuBench> open, Func<bool, MacmGpu> read, Func<GpuSample> sample, Func<UndervoltStop> check, Action<string> log, Action<int> sleep = null)
        { _stepper = stepper; _open = open; _read = read; _sample = sample; _check = check; _log = log ?? (_ => { }); _sleep = sleep ?? Thread.Sleep; }

        public UndervoltResult Run(Action<UndervoltPhase, int, int> progress = null)
        {
            var res = new UndervoltResult(); _hot = false;
            var g = _read(true);
            if (g == null) { res.Stop = UndervoltStop.NotApplied; return res; }
            if (g.Curve.Count == 0 || !g.CoreBoost.Available) { res.Stop = UndervoltStop.NoCurve; return res; }
            var id = g.GpuId;
            var clean = new GpuSettings { Curve = new int[0] };
            foreach (var k in new[] { "CoreBoost", "MemoryBoost", "CoreVoltage" }) if (g.Control(k).Available) clean.Values[k] = g.Control(k).Default;
            var back = GpuStepper.Back(g, clean);
            var floor = _stepper.UndervoltFloor(id);
            IGpuBench bench = null;
            UndervoltResult Undo(UndervoltStop why)
            {
                res.Stop = why; res.Kept = false;
                res.Restored = Put(g, back, true) == MacmApplyResult.Applied;
                HoldAgain?.Invoke(); _stepper.UndervoltTrying(id, null);
                _log("undervolt | " + id + " | " + why + " | nothing kept, values put back: " + res.Restored);
                return res;
            }
            try
            {
                LetGo?.Invoke();
                if (Put(g, clean) != MacmApplyResult.Applied) return Undo(UndervoltStop.NotApplied);
                bench = _open(); // here: it learns the right answers at factory values
                progress?.Invoke(UndervoltPhase.Warm, 0, 0);
                var run = Load(bench, Warm, out _);
                if (Stopping()) return Undo(Why());
                if (run.Bad) return Undo(UndervoltStop.UnstableBefore);
                progress?.Invoke(UndervoltPhase.Measure, 0, 0);
                run = Load(bench, Base, out var before);
                if (Stopping()) return Undo(Why());
                if (run.Bad) return Undo(UndervoltStop.UnstableBefore);
                res.Before = before;
                if (!(before.Mhz > 0)) return Undo(UndervoltStop.NoReading);

                // The curve moves with the temperature: the one of the hot card is the one that counts.
                g = _read(true);
                if (g == null || g.Curve.Count == 0) { g = g ?? _read(false); return Undo(UndervoltStop.NotApplied); }
                var factory = GpuCurve.Factory(g.Curve); var uv = g.Curve.Select(p => p.Uv).ToArray();
                var at = Array.FindIndex(factory, k => k >= before.Mhz.Value * 1000 - 8000);
                if (at < 0) at = Array.IndexOf(factory, factory.Max());
                var khz = factory[at];
                res.Khz = khz; res.FromUv = res.ToUv = uv[at];
                _log("undervolt | " + id + " | factory | " + Say(uv[at], khz, before, 1));

                int max = Math.Min(g.CoreBoost.Max, MaxOffsetKhz), min = g.CoreBoost.Min;
                bool Fits(int i) => i >= 0 && uv[i] >= LowestUv && uv[i] > floor && khz - factory[i] <= max;
                GpuSettings At(int i) => new GpuSettings { Curve = GpuCurve.Offsets(factory, GpuCurve.Flatten(GpuCurve.Move(factory, i, khz), i), min, max) };
                bool? Holds(TimeSpan time, out GpuSample s) // null = stop here, Why() or res.Stop says it
                {
                    var from = DateTime.UtcNow; var r = Load(bench, time, out s);
                    if (Stopping()) return null;
                    var crashed = _stepper.CrashSince(from);
                    if (!r.Bad && !crashed && s.Mhz > khz / 1000.0 + 45) { res.Stop = UndervoltStop.NotFollowed; return null; } // the card goes on with its own curve
                    if (!r.Bad && !crashed && r.Core >= before.Work * SlowerThan) return true; // a card short of voltage may also get slower without failing
                    res.Failed++;
                    // Out of there first: factory values, and only then the test again.
                    if (Put(g, clean) != MacmApplyResult.Applied) { res.Stop = UndervoltStop.NotApplied; return null; }
                    if (r.Lost) bench.Reopen();
                    return false;
                }
                UndervoltStop Stopped() => res.Stop != UndervoltStop.None ? res.Stop : Why();

                int good = at, bad = -1;
                while (true)
                {
                    var next = bad < 0 ? Math.Max(0, good - Coarse) : (good + bad) / 2;
                    if (bad < 0) while (next < good && !Fits(next)) next++;
                    if (next >= good || next <= bad) break;
                    progress?.Invoke(UndervoltPhase.Try, uv[next], khz);
                    _stepper.UndervoltTrying(id, uv[next]); // written down first: if the PC hangs, the next search stays above
                    if (Put(g, At(next)) != MacmApplyResult.Applied) return Undo(UndervoltStop.NotApplied);
                    res.Tried++;
                    var ok = Holds(Step, out var s);
                    _stepper.UndervoltTrying(id, null);
                    if (ok == null) return Undo(Stopped());
                    _log("undervolt | " + id + " | " + (ok.Value ? "holds" : "fails") + " | " + Say(uv[next], khz, s, s.Work / before.Work));
                    if (ok.Value) good = next; else bad = next;
                }

                // Back up a little: a short test misses what a long match finds.
                for (var pick = good + Margin; pick < at; pick += Margin)
                {
                    _stepper.UndervoltTrying(id, uv[pick]);
                    if (Put(g, At(pick)) != MacmApplyResult.Applied) return Undo(UndervoltStop.NotApplied);
                    progress?.Invoke(UndervoltPhase.Bursts, uv[pick], khz);
                    bool? ok = true; GpuSample after = null;
                    for (var i = 0; i < 8 && ok == true; i++) { ok = Holds(Burst, out _); if (ok == true) _sleep(2000); } // from rest to full load and back
                    if (ok == true) { progress?.Invoke(UndervoltPhase.Soak, uv[pick], khz); ok = Holds(Soak, out after); }
                    _stepper.UndervoltTrying(id, null);
                    if (ok == null) return Undo(Stopped());
                    if (ok == false) { _log("undervolt | " + id + " | long test fails | " + uv[pick] / 1000.0 + " mV"); if (pick + Margin >= at) return Undo(UndervoltStop.Unstable); continue; }
                    res.After = after; res.ToUv = uv[pick];
                    _log("undervolt | " + id + " | long test holds | " + Say(uv[pick], khz, after, after.Work / before.Work));
                    var tells = before.PowerW > 0 && after.PowerW > 0 || before.TempC > 0 && after.TempC > 0;
                    if (tells && !(after.PowerW <= before.PowerW * 0.97) && !(after.TempC <= before.TempC - 2) && after.Work < before.Work * 1.01) return Undo(UndervoltStop.None);
                    res.Settings = At(pick); foreach (var kv in clean.Values.Where(kv => kv.Key != "CoreBoost")) res.Settings.Values[kv.Key] = kv.Value;
                    res.Kept = true; return res;
                }
                return Undo(UndervoltStop.None); // no room below: already at the least it can use
            }
            catch { Undo(UndervoltStop.NotApplied); throw; }
            finally { (bench as IDisposable)?.Dispose(); }
        }

        static string Say(int uv, int khz, GpuSample s, double work) => string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0} mV, {1} MHz | runs at {2:0} MHz, {3:0} C, {4:0} W, work {5:0.0} %", uv / 1000.0, khz / 1000, s.Mhz, s.TempC, s.PowerW, work * 100);

        bool Stopping() => Why() != UndervoltStop.None;
        UndervoltStop Why() { var c = _check(); return c != UndervoltStop.None ? c : _hot ? UndervoltStop.TooHot : UndervoltStop.None; }

        // After a driver reset Afterburner takes a few seconds to answer again.
        MacmApplyResult Put(MacmGpu g, GpuSettings s, bool restoring = false)
        {
            for (var i = 0; ; i++)
            {
                var r = _stepper.ApplyCustom(g, s, restoring);
                if (r == MacmApplyResult.Applied || i == 3 || r != MacmApplyResult.Timeout && r != MacmApplyResult.Busy && r != MacmApplyResult.GpuChanged && r != MacmApplyResult.Incompatible) return r;
                _sleep(2000);
            }
        }

        /// <summary>Loads the card and gives the middle of what it did in the second half, when it has settled.</summary>
        GpuRun Load(IGpuBench bench, TimeSpan time, out GpuSample middle)
        {
            var seen = new List<GpuSample>(); var over = false;
            void Look() { try { var s = _sample(); if (s == null) return; if (s.TempC >= ThermalRules.GpuStopC) _hot = true; lock (seen) seen.Add(s); } catch (Exception e) { _log("undervolt | not read | " + e.Message); } }
            var watch = Task.Run(() => { while (true) { for (var i = 0; i < 10; i++) { if (Volatile.Read(ref over)) return; Thread.Sleep(50); } Look(); } });
            GpuRun run;
            try { run = bench.Run(time, Stopping); } finally { Volatile.Write(ref over, true); watch.Wait(); }
            if (seen.Count == 0) Look();
            var l = seen.Skip(seen.Count / 2).ToList();
            double? Mid(Func<GpuSample, double?> of) { var v = l.Select(of).Where(x => x > 0).Select(x => x.Value).OrderBy(x => x).ToList(); return v.Count == 0 ? (double?)null : v[v.Count / 2]; }
            middle = new GpuSample { Mhz = Mid(s => s.Mhz), Mv = Mid(s => s.Mv), TempC = Mid(s => s.TempC), PowerW = Mid(s => s.PowerW), Work = run.Core, HeldBackBy = l.Where(s => s.HeldBackBy != null).GroupBy(s => s.HeldBackBy).OrderByDescending(x => x.Count()).FirstOrDefault()?.Key };
            return run;
        }
    }
}
