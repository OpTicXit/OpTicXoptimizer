using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace OpTicX.App.Mouse
{
    // Sliding one-second window over event timestamps (Stopwatch ticks). Plain C#, no WPF.
    public class PollingStats
    {
        const double MaxGapSeconds = 0.1;
        readonly Queue<long> window = new Queue<long>();
        long last;
        double peak;

        public int Samples { get; private set; }
        public double PeakHz => peak;

        public void Reset() { window.Clear(); peak = 0; Samples = 0; }

        public void Add(long ticks)
        {
            if (window.Count > 0 && (ticks - last) > MaxGapSeconds * Stopwatch.Frequency) window.Clear(); // a pause must not drag the rate down
            window.Enqueue(ticks);
            last = ticks;
            Samples++;
            while (ticks - window.Peek() >= Stopwatch.Frequency) window.Dequeue();
            if (window.Count >= 10 && Span >= 0.1) peak = Math.Max(peak, Hz);
        }

        double Span => window.Count < 2 ? 0 : (last - window.Peek()) / (double)Stopwatch.Frequency;

        public double Hz => Span > 0 ? (window.Count - 1) / Span : 0;

        public double JitterMicroseconds
        {
            get
            {
                if (window.Count < 3) return 0;
                var intervals = new List<double>(window.Count);
                long prev = 0; var first = true;
                foreach (var t in window)
                {
                    if (!first) intervals.Add((t - prev) * 1e6 / Stopwatch.Frequency);
                    prev = t; first = false;
                }
                var mean = 0.0;
                foreach (var i in intervals) mean += i;
                mean /= intervals.Count;
                var sum = 0.0;
                foreach (var i in intervals) sum += (i - mean) * (i - mean);
                return Math.Sqrt(sum / intervals.Count);
            }
        }
    }
}
