using System;
using System.Threading;

namespace OpTicX.Engine.Analysis
{
    /// <summary>Keeps every logical processor busy until disposed. Low-priority threads, so the PC still answers.</summary>
    public sealed class CpuLoad : IDisposable
    {
        // Ends by itself even if its owner dies: a load test must never be left running.
        static readonly System.TimeSpan Limit = System.TimeSpan.FromSeconds(90);
        readonly System.Diagnostics.Stopwatch _age = System.Diagnostics.Stopwatch.StartNew();
        volatile bool _stop;
        public CpuLoad()
        {
            for (var i = 0; i < Environment.ProcessorCount; i++)
                new Thread(Work) { IsBackground = true, Priority = ThreadPriority.Lowest, Name = "OpTicX load test" }.Start();
        }
        void Work() { double x = 1.1; while (!_stop && _age.Elapsed < Limit) for (var i = 0; i < 200000; i++) x = Math.Sqrt(x * 1.7 + i) + 0.3; GC.KeepAlive(x); }
        public void Dispose() { _stop = true; }
    }
}
