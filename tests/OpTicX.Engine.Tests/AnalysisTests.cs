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
        [InlineData(null, false, PowerColumn.WarmDesktop)]
        [InlineData(null, true, PowerColumn.Hot)]
        [InlineData(ThermalState.Cold, false, PowerColumn.ColdDesktop)]
        [InlineData(ThermalState.Cold, true, PowerColumn.Laptop)]
        [InlineData(ThermalState.Hot, false, PowerColumn.Hot)]
        public void PowerColumn_WithoutReading_IsNeverCold(ThermalState? cpu, bool laptop, PowerColumn expected) =>
            Assert.Equal(expected, PowerLimits.Column(cpu == null ? null : new PcAnalysis { Cpu = cpu.Value }, laptop));

        [Fact]
        public void PowerLimits_SetTheCatalogValues_AndCanBeRepeated()
        {
            var spec = new OpTicX.Engine.Catalog.PowerSettingSpec { Scheme = "opticx", Mode = "ac", Subgroup = "s", Setting = "36687f9e-e3a5-4dbf-b1dc-15eb381c6863", Applied = "0", Default = "45" };
            var cat = new OpTicX.Engine.Catalog.Catalog { Tweaks = { new OpTicX.Engine.Catalog.TweakDefinition { Changes = new System.Collections.Generic.List<OpTicX.Engine.Catalog.ChangeSpec> { new OpTicX.Engine.Catalog.ChangeSpec { PowerSetting = spec } } } } };
            PowerLimits.ApplyTo(cat, PowerColumn.Hot, (a, b) => 33); Assert.Equal("33", spec.Applied);
            PowerLimits.ApplyTo(cat, PowerColumn.Hot, (a, b) => null); Assert.Equal("45", spec.Applied);
            PowerLimits.ApplyTo(cat, PowerColumn.Laptop, null); Assert.Equal("25", spec.Applied);
            PowerLimits.ApplyTo(cat, PowerColumn.ColdDesktop, null); Assert.Equal("0", spec.Applied);
        }

        // 0.7.0 refused to open: on these PCs the best value is the Windows one, and the validator took it for a catalog mistake.
        [Theory]
        [InlineData(PowerColumn.ColdDesktop)]
        [InlineData(PowerColumn.WarmDesktop)]
        [InlineData(PowerColumn.Laptop)]
        [InlineData(PowerColumn.Hot)]
        public void RealCatalog_IsValidOnEveryKindOfPc(PowerColumn column)
        {
            var root = new DirectoryInfo(AppContext.BaseDirectory); while (!File.Exists(Path.Combine(root.FullName, "OpTicX.sln"))) root = root.Parent;
            var cat = OpTicX.Engine.Catalog.CatalogLoader.LoadFromDirectory(Path.Combine(root.FullName, "catalog"));
            var specs = cat.Tweaks.SelectMany(t => t.Changes ?? new System.Collections.Generic.List<OpTicX.Engine.Catalog.ChangeSpec>()).Select(c => c.PowerSetting).Where(s => s != null).ToList();
            // Windows' value: unknown, the same as the catalog default, or anything else.
            foreach (var windows in new Func<string, string, uint?>[] { null, (g, s) => uint.Parse(specs.First(x => x.Setting == s).Default), (g, s) => 0, (g, s) => 100 })
            {
                PowerLimits.ApplyTo(cat, column, windows);
                Assert.Empty(OpTicX.Engine.Catalog.CatalogValidator.Validate(cat));
                Assert.True(new OpTicX.App.ViewModels.MainViewModel(() => new OpTicX.Engine.Engine.CliContext { Catalog = cat }, new OpTicX.App.Infrastructure.Localizer(Path.Combine(Path.GetTempPath(), "opticx-" + Path.GetRandomFileName(), "language.txt"), new System.Globalization.CultureInfo("en-US"))).IsLoaded);
            }
            // The same value written in the catalog file is still a mistake.
            var bad = specs.First(x => x.Setting.StartsWith("36687f9e")); bad.ForThisPc = false; bad.Applied = bad.Default;
            Assert.Single(OpTicX.Engine.Catalog.CatalogValidator.Validate(cat));
        }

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
