using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;

namespace OpTicX.Engine.Power
{
    /// <summary>Work done per second: all cores, one core, and short bursts after a pause (the closest to a game's frames).</summary>
    public class CpuScore
    {
        public double All, One, Burst;

        /// <summary>1 = the same as the other, 1.05 = 5 % faster. The three count the same.</summary>
        public double Against(CpuScore other) => Math.Pow(All / other.All * (One / other.One) * (Burst / other.Burst), 1 / 3.0);

        public static CpuScore Median(IReadOnlyList<CpuScore> runs)
        {
            double M(Func<CpuScore, double> f) { var v = runs.Select(f).OrderBy(x => x).ToList(); return v.Count % 2 == 1 ? v[v.Count / 2] : (v[v.Count / 2 - 1] + v[v.Count / 2]) / 2; }
            return new CpuScore { All = M(r => r.All), One = M(r => r.One), Burst = M(r => r.Burst) };
        }
    }

    public enum TuneStop { None, Cancelled, TooHot, Unplugged }

    public class TuneChange { public PowerSettingInfo Setting; public uint From, To; }

    public class TuneResult
    {
        public TuneStop Stop;
        public int Tested;
        /// <summary>Empty when nothing beat the values the PC already had.</summary>
        public IReadOnlyList<TuneChange> Changes = new TuneChange[0];
        public CpuScore Before, After;
        /// <summary>Smallest gain that counts, in %: it grows with how much this PC varies on its own.</summary>
        public double Margin;
        /// <summary>The PC varied so much on its own that the test could not tell a better value from luck.</summary>
        public bool Noisy => Margin >= CpuTuner.NoisyMargin;
        public double Gain => After == null ? 0 : (After.Against(Before) - 1) * 100;
    }

    /// <summary>
    /// Tries the processor's power settings on this PC, one at a time and each at its limits, and keeps only what measures faster.
    /// The most aggressive value is not always the fastest: a hot processor lowers its clock.
    /// </summary>
    public class CpuTuner
    {
        public const double MinGain = 1.5;
        /// <summary>From here on, in %, the result is called unreliable instead of «you already had the best».</summary>
        public const double NoisyMargin = 10;

        // The ones that decide how fast the processor gets to its top speed, with the values worth trying. Only those this PC accepts are used.
        static readonly KeyValuePair<string, uint[]>[] Levers =
        {
            new KeyValuePair<string, uint[]>("be337238-0d82-4146-a960-4f3749d470c7", new uint[] { 2, 1, 4, 5 }),    // boost: aggressive, on, efficient aggressive, aggressive at guaranteed
            new KeyValuePair<string, uint[]>("36687f9e-e3a5-4dbf-b1dc-15eb381c6863", new uint[] { 0, 20, 40 }),     // speed over saving: 0 = all speed
            new KeyValuePair<string, uint[]>("893dee8e-2bef-41e0-89c6-b55d0929964c", new uint[] { 100, 50, 5 }),    // lowest speed
            new KeyValuePair<string, uint[]>("0cc5b647-c1df-4637-891a-dec35c318583", new uint[] { 100, 50 }),       // cores kept awake
            new KeyValuePair<string, uint[]>("465e1f50-b610-473a-ab58-00d1077dc418", new uint[] { 2, 3, 0 }),       // how it speeds up: rocket, ideal aggressive, ideal
        };

        readonly Action<PowerSettingInfo, uint> write;
        readonly Func<CpuScore> bench; // null = it had to stop
        readonly Func<TuneStop> stop;

        public CpuTuner(Action<PowerSettingInfo, uint> write, Func<CpuScore> bench, Func<TuneStop> stop) { this.write = write; this.bench = bench; this.stop = stop; }

        static IReadOnlyList<KeyValuePair<PowerSettingInfo, uint[]>> Plan(IEnumerable<PowerSettingInfo> settings) =>
            Levers.Select(l => new KeyValuePair<PowerSettingInfo, uint[]>(settings.FirstOrDefault(s => string.Equals(s.SettingGuid, l.Key, StringComparison.OrdinalIgnoreCase)), l.Value))
                .Where(l => l.Key != null).Select(l => new KeyValuePair<PowerSettingInfo, uint[]>(l.Key, l.Value.Where(v => v != l.Key.Ac && PowerRecommendations.Accepts(l.Key, v)).ToArray()))
                .Where(l => l.Value.Length > 0).ToList();

        /// <summary>progress: tests done and tests in total (an estimate until the end).</summary>
        public TuneResult Run(IReadOnlyList<PowerSettingInfo> settings, Action<int, int> progress = null)
        {
            var plan = Plan(settings);
            var result = new TuneResult();
            int total = 4 + plan.Sum(l => l.Value.Length) + 4, done = 0;
            var now = plan.ToDictionary(l => l.Key, l => l.Key.Ac); // what is written right now
            void Set(PowerSettingInfo s, uint v) { if (now[s] == v) return; now[s] = v; write(s, v); }
            void Restore() { foreach (var s in now.Keys.ToList()) Set(s, s.Ac); }
            CpuScore Measure() { var s = stop() == TuneStop.None ? bench() : null; progress?.Invoke(++done, total); return s; }

            var finished = false;
            try
            {
                // The first one only warms the processor up: cold, anything looks faster.
                var runs = new List<CpuScore>();
                for (var i = 0; i < 4; i++) { var s = Measure(); if (s == null) return Stopped(result); if (i > 0) runs.Add(s); }
                var start = result.Before = CpuScore.Median(runs);
                result.Margin = Math.Max(MinGain, (runs.Max(r => r.Against(start)) - runs.Min(r => r.Against(start))) * 100);

                var best = plan.ToDictionary(l => l.Key, l => l.Key.Ac);
                var top = 1.0;
                foreach (var lever in plan)
                {
                    foreach (var v in lever.Value)
                    {
                        Set(lever.Key, v);
                        var s = Measure(); if (s == null) return Stopped(result);
                        result.Tested++;
                        var index = s.Against(start);
                        if (index > top * (1 + result.Margin / 100)) { top = index; best[lever.Key] = v; }
                    }
                    Set(lever.Key, best[lever.Key]);
                }

                // With so many tries, one wins by luck: before and after again, taking turns.
                if (best.Any(b => b.Value != b.Key.Ac))
                {
                    var before = new List<CpuScore>(); var after = new List<CpuScore>();
                    for (var i = 0; i < 2; i++)
                    {
                        Restore(); var a = Measure(); if (a == null) return Stopped(result); before.Add(a);
                        foreach (var b in best) Set(b.Key, b.Value);
                        var c = Measure(); if (c == null) return Stopped(result); after.Add(c);
                    }
                    result.Before = CpuScore.Median(before); result.After = CpuScore.Median(after);
                    if (result.Gain >= result.Margin) { result.Changes = best.Where(b => b.Value != b.Key.Ac).Select(b => new TuneChange { Setting = b.Key, From = b.Key.Ac, To = b.Value }).ToList(); finished = true; }
                }
                return result;
            }
            finally { if (!finished) Restore(); }
        }

        TuneResult Stopped(TuneResult r) { r.Stop = stop(); if (r.Stop == TuneStop.None) r.Stop = TuneStop.Cancelled; r.Before = r.After = null; return r; }
    }

    /// <summary>The test itself: about 8 seconds. It asks several times a second whether it has to stop.</summary>
    public static class CpuBench
    {
        public static CpuScore Run(Func<bool> stop)
        {
            Thread.Sleep(1000); // Windows takes a moment to use a new power value
            var all = Work(Environment.ProcessorCount, 5000, stop);
            var one = stop() ? 0 : Work(1, 2000, stop);
            double spent = 0; const int bursts = 25;
            for (var i = 0; i < bursts && !stop(); i++)
            {
                Thread.Sleep(40); // long enough for the processor to slow down
                var t = Stopwatch.StartNew(); Chunk(); Chunk(); Chunk(); spent += t.Elapsed.TotalSeconds;
            }
            return stop() || all <= 0 || one <= 0 ? null : new CpuScore { All = all, One = one, Burst = bursts / spent };
        }

        // Chunks per second over the given threads.
        static double Work(int threads, int ms, Func<bool> stop)
        {
            long chunks = 0; var over = false;
            var pool = Enumerable.Range(0, threads).Select(_ => new Thread(() => { long n = 0; while (!Volatile.Read(ref over)) { Chunk(); n++; } Interlocked.Add(ref chunks, n); }) { IsBackground = true, Name = "OpTicX test" }).ToList();
            var clock = Stopwatch.StartNew();
            try
            {
                foreach (var t in pool) t.Start();
                while (clock.ElapsedMilliseconds < ms && !stop()) Thread.Sleep(100);
            }
            finally { Volatile.Write(ref over, true); }
            foreach (var t in pool) t.Join();
            return chunks / clock.Elapsed.TotalSeconds;
        }

        static double sink;
        // About a millisecond of mixed arithmetic.
        static void Chunk()
        {
            double x = 1.1; uint h = 17;
            for (var i = 0; i < 100000; i++) { x = Math.Sqrt(x * 1.7 + i) + 0.3; h = h * 31 + (uint)i; }
            Volatile.Write(ref sink, x + h);
        }
    }
}
