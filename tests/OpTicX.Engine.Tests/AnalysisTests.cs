using System;
using System.IO;
using System.Linq;
using OpTicX.Engine.Analysis;
using OpTicX.Engine.Overclock;
using OpTicX.Engine.Power;
using OpTicX.Engine.SystemAccess;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class AnalysisTests
    {
        static readonly DateTime Now = new DateTime(2026, 12, 12, 10, 0, 0, DateTimeKind.Utc);

        static LiveSample S(double cpu, double? cpuC, double? gpuLoad = null, double? gpuC = null, double mhz = 4000)
        {
            var s = new LiveSample { Cpu = cpu, Sensors = new SensorSnapshot { CpuTempC = cpuC, CpuMhz = mhz } };
            if (gpuC.HasValue) s.Sensors.Gpus.Add(new GpuSensors { Name = "g", LoadPercent = gpuLoad, TempC = gpuC });
            return s;
        }

        static AnalysisRecorder Short(double? idleC, double? loadC, double gpuLoad = 95, double gpuC = 70, double endMhz = 4000)
        {
            var r = new AnalysisRecorder(AnalysisMode.Short);
            for (var i = 0; i < 30; i++) r.Add(S(3, idleC, 0, 40), false);
            for (var i = 0; i < 60; i++) r.Add(S(99, loadC, gpuLoad, gpuC, i < 20 ? 4000 : endMhz), false);
            return r;
        }

        [Theory]
        [InlineData(40.0, 79.0, ThermalState.Cold)]
        [InlineData(40.0, 80.0, ThermalState.Warm)]
        [InlineData(40.0, 90.0, ThermalState.Hot)]
        [InlineData(28.0, 29.0, ThermalState.NoData)] // the sensor does not react: it is not the processor
        [InlineData(null, null, ThermalState.NoData)]
        public void Short_CpuState(double? idle, double? load, ThermalState expected)
        {
            var r = Short(idle, load);
            Assert.Equal(AnalysisStop.Finished, r.Stop);
            Assert.Equal(expected, r.Result("h", Now).Cpu);
        }

        [Fact]
        public void Gpu_CountsOnlyWhenThatCardWorked()
        {
            Assert.Equal(ThermalState.Cold, Short(40, 70).Result("h", Now).Gpu);
            Assert.Equal(ThermalState.Warm, Short(40, 70, gpuC: 78).Result("h", Now).Gpu);
            Assert.Equal(ThermalState.NoData, Short(40, 70, gpuLoad: 5).Result("h", Now).Gpu);
        }

        [Fact]
        public void ClockDrop_IsHeatOnlyWhenHot()
        {
            Assert.Equal(ThermalState.Hot, Short(40, 87, endMhz: 3000).Result("h", Now).Cpu);
            Assert.Equal(ThermalState.Cold, Short(40, 70, endMhz: 3000).Result("h", Now).Cpu);
        }

        [Fact]
        public void Short_StopsItself_WhenTooHot_OrUnplugged()
        {
            var r = new AnalysisRecorder(AnalysisMode.Short);
            r.Add(S(3, 99.9), false); Assert.Equal(AnalysisStop.None, r.Stop);
            r.Add(S(4, 100), false);
            Assert.Equal(AnalysisStop.CpuTooHot, r.Stop); Assert.Equal(ThermalState.Hot, r.Result("h", Now).Cpu);
            r = new AnalysisRecorder(AnalysisMode.Short); r.Add(S(3, 40, 90, 98.9), false); Assert.Equal(AnalysisStop.None, r.Stop); r.Add(S(3, 40, 90, 99), false);
            Assert.Equal(AnalysisStop.GpuTooHot, r.Stop); Assert.Equal(ThermalState.Hot, r.Result("h", Now).Gpu);
            r = new AnalysisRecorder(AnalysisMode.Short); r.Add(S(3, 40), true);
            Assert.Equal(AnalysisStop.Unplugged, r.Stop); Assert.Null(r.Result("h", Now));
            r = new AnalysisRecorder(AnalysisMode.Short); r.Add(S(3, 40), false); Assert.False(r.Loading); r.Cancel();
            Assert.Null(r.Result("h", Now));
        }

        [Fact]
        public void Play_NeedsFiveMinutesOfLoad()
        {
            var r = new AnalysisRecorder(AnalysisMode.Play);
            for (var i = 0; i < 20; i++) r.Add(S(3, 45, 0, 40), false);
            for (var i = 0; i < 299; i++) r.Add(S(50, 82, 97, 76), false);
            Assert.False(r.EnoughData);
            r.Add(S(50, 82, 97, 76), false); r.Finish();
            var a = r.Result("h", Now);
            Assert.Equal(ThermalState.Warm, a.Cpu); Assert.Equal(ThermalState.Warm, a.Gpu);
            r = new AnalysisRecorder(AnalysisMode.Play); r.Add(S(50, 82), false); r.Finish();
            Assert.Null(r.Result("h", Now));
        }

        [Theory]
        [InlineData(null, false, false)]
        [InlineData(null, true, true)]
        [InlineData(ThermalState.Cold, true, false)]
        [InlineData(ThermalState.Hot, false, true)]
        public void CpuHot_LaptopWithoutReading_CountsAsHot(ThermalState? cpu, bool laptop, bool expected) =>
            Assert.Equal(expected, PowerLimits.CpuHot(cpu == null ? null : new PcAnalysis { Cpu = cpu.Value }, laptop));

        [Fact]
        public void Store_ExpiresByAge_HardwareAndDamage()
        {
            var dir = Path.Combine(Path.GetTempPath(), "opticx-an-" + Guid.NewGuid().ToString("N")); var file = Path.Combine(dir, "analysis.json");
            try
            {
                var hw = new HardwareInfo { Cpu = new CpuInfo { Name = "c" }, TotalRamBytes = 16L << 30 }; hw.Gpus.Add(new GpuInfo { Name = "g" });
                var id = PcAnalysis.HardwareId(hw); var st = new AnalysisStore(file);
                Assert.Null(st.Load(() => id, Now));
                st.Save(Short(40, 70).Result(id, Now));
                Assert.Equal(70, st.Load(() => id, Now.AddDays(90)).CpuLoadC);
                Assert.Null(st.Load(() => id, Now.AddDays(91)));
                Assert.Null(st.Load(() => null, Now));
                hw.TotalRamBytes = 32L << 30;
                Assert.Null(st.Load(() => PcAnalysis.HardwareId(hw), Now));
                File.WriteAllText(file, "{broken"); Assert.Null(st.Load(() => id, Now));
            }
            finally { Directory.Delete(dir, true); }
        }
    }
}
