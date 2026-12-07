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
        public void FirstReadIsDiscarded()
        {
            var c = new FakeCounters();
            var r = Make(c, out var timers);
            r.Start(); timers[0].Fire();
            Assert.Empty(r.History); // the first counter read covers almost no time
            timers[0].Fire();
            Assert.Single(r.History);
        }

        [Fact]
        public void Start_SamplesImmediatelyAndOnTick()
        {
            var c = new FakeCounters();
            var r = Make(c, out var timers);
            int raised = 0; r.Sampled += (s, e) => raised++;
            r.Start(); timers[0].Fire(); // first read is the dropped warm-up
            Assert.Empty(r.History); // nothing on the caller's thread
            timers[0].Fire(); timers[0].Fire();
            Assert.Equal(2, r.History.Count);
            timers[0].Fire();
            Assert.Equal(3, r.History.Count);
            Assert.Equal(3, raised);
            Assert.Equal(10, r.Last.Cpu);
            Assert.Equal(1000, r.Last.AvailableRam);
        }

        [Fact]
        public void History_KeepsLast300_RecentGivesTail()
        {
            var c = new FakeCounters();
            var r = Make(c, out var timers);
            r.Start(); timers[0].Fire(); timers[0].Fire(); // first read is the dropped warm-up
            for (int i = 1; i <= 310; i++) { c.Cpu = i; timers[0].Fire(); }
            Assert.Equal(300, r.History.Count);
            Assert.Equal(310, r.History[299].Cpu);
            Assert.Equal(11, r.History[0].Cpu);
            var tail = r.Recent(60);
            Assert.Equal(60, tail.Count);
            Assert.Equal(251, tail[0].Cpu);
            Assert.Equal(310, tail[59].Cpu);
        }

        [Fact]
        public void ThrowingCounter_GivesNullAndKeepsRunning()
        {
            var c = new FakeCounters { GpuThrows = true };
            var r = Make(c, out var timers);
            r.Start(); timers[0].Fire(); timers[0].Fire(); // first read is the dropped warm-up
            Assert.Null(r.Last.Gpu);
            Assert.Equal(10, r.Last.Cpu);
            Assert.True(r.IsRunning);
        }

        [Fact]
        public void Stop_DisposesTimerAndStopsSampling()
        {
            var c = new FakeCounters();
            var r = Make(c, out var timers);
            r.Start(); r.Start(); timers[0].Fire(); timers[0].Fire(); // first read is the dropped warm-up
            Assert.Single(timers);
            r.Stop(); r.Stop();
            Assert.True(timers[0].Disposed);
            Assert.False(r.IsRunning);
            timers[0].Tick();
            Assert.Single(r.History); // only the one before Stop
        }

        [Fact]
        public void ThrowingSubscriber_DoesNotEscapeTick()
        {
            var r = Make(new FakeCounters(), out var timers);
            r.Sampled += (s, e) => throw new InvalidOperationException("x");
            r.Start(); timers[0].Fire(); // first read is the dropped warm-up
            timers[0].Fire();
            Assert.Single(r.History);
        }

        [Fact]
        public void Project_SkipsThrowingDriveKeepsOthers()
        {
            var res = LiveReadings.Project(new[] { "C", "bad", "D" }, n =>
            {
                if (n == "bad") throw new System.IO.IOException();
                return new DriveUsage { Name = n };
            });
            Assert.Equal(new[] { "C", "D" }, new List<DriveUsage>(res).ConvertAll(d => d.Name));
        }
    }
}
