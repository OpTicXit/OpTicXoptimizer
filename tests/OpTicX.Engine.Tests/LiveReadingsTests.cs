using System;
using System.Collections.Generic;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class LiveReadingsTests
    {
        private class ManualTimer : IDisposable
        {
            public Action Tick; public bool Disposed;
            public void Dispose() { Disposed = true; }
            public void Fire() { if (!Disposed) Tick(); }
        }

        private static LiveReadings Make(FakeCounters c, out List<ManualTimer> timers)
        {
            var list = new List<ManualTimer>();
            timers = list;
            return new LiveReadings(c, () => new List<DriveUsage>(), (_, a) => { var t = new ManualTimer { Tick = a }; list.Add(t); return t; });
        }

        [Fact]
        public void Start_SamplesImmediatelyAndOnTick()
        {
            var c = new FakeCounters();
            var r = Make(c, out var timers);
            int raised = 0; r.Sampled += (s, e) => raised++;
            r.Start();
            Assert.Single(r.History);
            timers[0].Fire(); timers[0].Fire();
            Assert.Equal(3, r.History.Count);
            Assert.Equal(3, raised);
            Assert.Equal(10, r.Last.Cpu);
            Assert.Equal(1000, r.Last.AvailableRam);
        }

        [Fact]
        public void History_KeepsLast60()
        {
            var c = new FakeCounters();
            var r = Make(c, out var timers);
            r.Start();
            for (int i = 1; i <= 70; i++) { c.Cpu = i; timers[0].Fire(); }
            Assert.Equal(60, r.History.Count);
            Assert.Equal(70, r.History[59].Cpu);
            Assert.Equal(11, r.History[0].Cpu);
        }

        [Fact]
        public void ThrowingCounter_GivesNullAndKeepsRunning()
        {
            var c = new FakeCounters { GpuThrows = true };
            var r = Make(c, out _);
            r.Start();
            Assert.Null(r.Last.Gpu);
            Assert.Equal(10, r.Last.Cpu);
            Assert.True(r.IsRunning);
        }

        [Fact]
        public void Stop_DisposesTimerAndStopsSampling()
        {
            var c = new FakeCounters();
            var r = Make(c, out var timers);
            r.Start(); r.Start();
            Assert.Single(timers);
            r.Stop(); r.Stop();
            Assert.True(timers[0].Disposed);
            Assert.False(r.IsRunning);
            timers[0].Tick();
            Assert.Single(r.History);
        }
    }
}
