using OpTicX.Engine.Analysis;

namespace OpTicX.Engine.Overclock
{
    /// <summary>How far OpTicX lets a graphics card go, from its temperature under load. An estimate: only testing each step proves it.</summary>
    public class GpuLimits
    {
        public int CoreKhz, MemoryKhz; // over the factory clock
        public bool MaxPower;

        public static GpuLimits For(ThermalState gpu, bool recentErrors)
        {
            if (recentErrors) return new GpuLimits();
            switch (gpu)
            {
                case ThermalState.Cold: return new GpuLimits { CoreKhz = 150000, MemoryKhz = 800000, MaxPower = true };
                case ThermalState.Warm: return new GpuLimits { CoreKhz = 75000, MemoryKhz = 400000 };
                default: return new GpuLimits(); // hot or not measured: factory values
            }
        }
    }
}
