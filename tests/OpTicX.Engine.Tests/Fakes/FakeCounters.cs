using System;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Tests.Fakes
{
    public class FakeCounters : ILiveCounters
    {
        public double? Cpu = 10;
        public double? Gpu = 20;
        public long? Ram = 1000;
        public bool GpuThrows;
        public double? CpuPercent() => Cpu;
        public double? GpuPercent() { if (GpuThrows) throw new InvalidOperationException("x"); return Gpu; }
        public long? AvailableRamBytes() => Ram;
    }
}
