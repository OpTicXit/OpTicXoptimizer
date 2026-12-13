using System;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using OpTicX.Engine.Overclock;

namespace OpTicX.Engine.Analysis
{
    public enum ThermalState { NoData, Cold, Warm, Hot }
    public enum AnalysisMode { Short, Play }
    public enum AnalysisStop { None, Finished, CpuTooHot, GpuTooHot, Unplugged, Cancelled }

    /// <summary>What a load test measured on this PC. Kept only on this PC.</summary>
    [DataContract]
    public class PcAnalysis
    {
        [DataMember] public DateTime AtUtc { get; set; }
        [DataMember] public AnalysisMode Mode { get; set; }
        [DataMember] public AnalysisStop Stop { get; set; }
        [DataMember] public string Hardware { get; set; }
        [DataMember] public ThermalState Cpu { get; set; }
        [DataMember] public ThermalState Gpu { get; set; }
        [DataMember] public double? CpuIdleC { get; set; }
        [DataMember] public double? CpuLoadC { get; set; }
        [DataMember] public double? GpuIdleC { get; set; }
        [DataMember] public double? GpuLoadC { get; set; }
        [DataMember] public double? CpuMhz { get; set; } // sustained, at the end of the load
        [DataMember] public bool CpuThrottled { get; set; }

        // Changes when the CPU, a GPU or the amount of RAM changes.
        public static string HardwareId(HardwareInfo hw) => hw == null ? null
            : string.Join("|", new[] { hw.Cpu?.Name?.Trim(), (hw.TotalRamBytes >> 30).ToString() }.Concat(hw.Gpus.Select(g => g.Name?.Trim()).OrderBy(x => x, StringComparer.Ordinal)));
    }

    public static class ThermalRules
    {
        // The author's choice. They only end the test; from 90 °C the processor and 83 °C the card are already "hot".
        public const double CpuStopC = 100, GpuStopC = 99;

        // A sensor that does not move under load is not the processor's: no data, never "cold".
        public static ThermalState Cpu(double? idleC, double? loadC, bool throttled)
        {
            if (!loadC.HasValue || !idleC.HasValue || loadC.Value - idleC.Value < 5) return ThermalState.NoData;
            return loadC.Value >= 90 || throttled ? ThermalState.Hot : loadC.Value >= 80 ? ThermalState.Warm : ThermalState.Cold;
        }

        public static ThermalState Gpu(double? loadC) =>
            !loadC.HasValue ? ThermalState.NoData : loadC.Value >= 83 ? ThermalState.Hot : loadC.Value >= 75 ? ThermalState.Warm : ThermalState.Cold;
    }

    /// <summary>The last result. Expires after 90 days or when the hardware changes.</summary>
    public class AnalysisStore
    {
        public static readonly TimeSpan MaxAge = TimeSpan.FromDays(90);
        static readonly DataContractJsonSerializer Json = new DataContractJsonSerializer(typeof(PcAnalysis));
        readonly string _file;
        readonly Action<string> _ensureDir;

        public AnalysisStore(string file, Action<string> ensureDir = null) { _file = file; _ensureDir = ensureDir ?? (d => Directory.CreateDirectory(d)); }

        public void Save(PcAnalysis a)
        {
            _ensureDir(Path.GetDirectoryName(_file));
            using (var m = new MemoryStream()) { Json.WriteObject(m, a); File.WriteAllBytes(_file, m.ToArray()); }
        }

        // hardwareId null = hardware could not be read: the result is not trusted. Never throws.
        public PcAnalysis Load(Func<string> hardwareId, DateTime nowUtc)
        {
            try
            {
                if (!File.Exists(_file)) return null;
                PcAnalysis a;
                using (var s = File.OpenRead(_file)) a = (PcAnalysis)Json.ReadObject(s);
                if (a == null || a.AtUtc > nowUtc.AddDays(1) || nowUtc - a.AtUtc > MaxAge) return null;
                var id = hardwareId();
                return id != null && id == a.Hardware ? a : null;
            }
            catch (Exception) { return null; }
        }

        public void Delete() { if (File.Exists(_file)) File.Delete(_file); }
    }
}
