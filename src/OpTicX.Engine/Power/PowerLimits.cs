using OpTicX.Engine.Analysis;

namespace OpTicX.Engine.Power
{
    public static class PowerLimits
    {
        /// <summary>True when the processor runs hot, or when a laptop gives no reliable reading.</summary>
        public static bool CpuHot(PcAnalysis a, bool laptop)
        {
            var cpu = a?.Cpu ?? ThermalState.NoData;
            return cpu == ThermalState.Hot || cpu == ThermalState.NoData && laptop;
        }
    }
}
