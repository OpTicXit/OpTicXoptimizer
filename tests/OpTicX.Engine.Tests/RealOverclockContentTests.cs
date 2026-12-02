using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using OpTicX.Engine.Overclock;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class RealOverclockContentTests
    {
        static OverclockContent Load()
        {
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "OpTicX.sln"))) dir = dir.Parent;
            Assert.NotNull(dir);
            return OverclockContent.Load(Path.Combine(dir.FullName, "catalog-notes", "overclock.yml"));
        }

        static readonly string[] Brands = { "asus", "msi", "gigabyte", "asrock", "generic" };

        [Fact]
        public void Real_content_loads_with_all_guides()
        {
            var c = Load();
            var keys = Brands.SelectMany(b => new[] { "ram-xmp-", "ram-expo-", "cpu-intel-", "cpu-amd-" }.Select(k => k + b))
                .Concat(new[] { "ram-laptop", "cpu-locked" }).ToList();
            Assert.Equal(22, keys.Count);
            foreach (var k in keys)
            {
                Assert.True(c.Guides.TryGetValue(k, out var g), "no guide " + k);
                Assert.True(!string.IsNullOrWhiteSpace(g?.Es) && !string.IsNullOrWhiteSpace(g?.En), k + " missing es/en");
            }
            Assert.Equal(22, c.Guides.Count);
            Assert.Equal("Este procesador viene bloqueado de fábrica: no se puede subir. OpTicX ya lo deja en su turbo máximo.", c.Guides["cpu-locked"].Es);
        }

        // Safety warnings must come before the steps, since people follow them top-down.
        [Fact]
        public void Real_guides_put_safety_warnings_first()
        {
            var c = Load();
            foreach (var b in Brands)
            {
                var intel = c.Guides["cpu-intel-" + b];
                Assert.True(intel.Es.StartsWith("Antes de empezar: si tu procesador es Intel Core de 13.ª o 14.ª generación"), "cpu-intel-" + b + " es");
                Assert.True(intel.En.StartsWith("Before you start: if your processor is a 13th or 14th gen Intel Core"), "cpu-intel-" + b + " en");
                var expo = c.Guides["ram-expo-" + b];
                Assert.True(expo.Es.StartsWith("En placas AM5, actualiza antes la BIOS"), "ram-expo-" + b + " es");
                Assert.True(expo.En.StartsWith("On AM5 boards, update the BIOS first"), "ram-expo-" + b + " en");
            }
            Assert.Contains("Disabled – Enforce All limits", c.Guides["cpu-intel-asus"].Es);
            Assert.Contains("Disabled – Enforce All limits", c.Guides["cpu-intel-asus"].En);
        }

        static CpuVerdict Cpu(OverclockContent c, string name) =>
            CpuAnalysis.Analyze(new CpuInfo { Name = name, Manufacturer = "x", Cores = 6, Threads = 12 }, false, c);

        static int? Part(OverclockContent c, string part) =>
            RamAnalysis.Analyze(new HardwareInfo { Ram = new List<RamModule> { new RamModule { CapacityBytes = 8L << 30, PartNumber = part, SpeedMts = 2133, ConfiguredMts = 2133 } } }, c).PartNumberMts;

        [Fact]
        public void Real_patterns_compile_and_match_examples()
        {
            var c = Load();
            Assert.NotEmpty(c.UnlockedCpuPatterns);
            Assert.NotEmpty(c.RamPartPatterns);
            foreach (var p in c.UnlockedCpuPatterns.Concat(c.RamPartPatterns.Select(r => r.Regex)))
            {
                Assert.True(p.StartsWith(@"\A") && p.EndsWith(@"\z"), "not anchored: " + p);
                Assert.DoesNotContain(@"\d", p);
                new Regex(p, RegexOptions.CultureInvariant); // throws if invalid
            }
            foreach (var r in c.RamPartPatterns) Assert.Contains("(?<mts>", r.Regex);

            // Judged as desktop on purpose: the locked ones must fail the patterns themselves, not only the laptop check.
            foreach (var n in new[] { "12th Gen Intel(R) Core(TM) i5-12600K", "13th Gen Intel(R) Core(TM) i9-13900KS", "Intel(R) Core(TM) i7-4790K CPU @ 4.00GHz",
                                      "Intel(R) Core(TM) i9-10980XE CPU @ 3.00GHz", "Intel(R) Core(TM) Ultra 7 265KF",
                                      "AMD Ryzen 7 7800X3D 8-Core Processor", "AMD Ryzen 5 5600 6-Core Processor", "AMD Ryzen 5 5600G with Radeon Graphics",
                                      "AMD Ryzen 7 PRO 5750GE with Radeon Graphics", "AMD Ryzen 9 5950X 16-Core Processor" })
                Assert.True(Cpu(c, n) == CpuVerdict.Unlocked, n + " should be unlocked");
            foreach (var n in new[] { "AMD Ryzen 7 5800H with Radeon Graphics", "AMD Athlon Silver 3050U with Radeon Graphics", "11th Gen Intel(R) Core(TM) i5-1135G7 @ 2.40GHz",
                                      "AMD Ryzen 9 6900HS with Radeon Graphics", "AMD Ryzen 5 5500U with Radeon Graphics", "Intel(R) Core(TM) i7-8750H CPU @ 2.20GHz",
                                      "Intel(R) Core(TM) i9-8950HK CPU @ 2.90GHz", "12th Gen Intel(R) Core(TM) i5-12400F", "AMD Ryzen 7 5800X3D 8-Core Processor",
                                      "Intel(R) Celeron(R) N4020 CPU @ 1.10GHz" })
                Assert.True(Cpu(c, n) == CpuVerdict.Locked, n + " should be locked");

            var parts = new Dictionary<string, int?>
            {
                ["CMK16GX4M2B3200C16"] = 3200, ["CMH32GX5M2B6000C30"] = 6000, ["F4-3600C16D-16GTZNC"] = 3600, ["F5-6000J3038F16GX2-TZ5RK"] = 6000,
                ["KF432C16BB/8"] = 3200, ["KF556C40BBK2-32"] = 5600, ["KF426C16BB/8"] = null, // 26 = 2666: x100 would understate it, so no guess
                ["BL8G32C16U4B.M8FE1"] = 3200, ["BLS8G4D240FSB"] = 2400, ["CT8G4DFS824A"] = 2400, ["CT16G4DFRA32A.C8FE"] = 3200, ["CT16G56C46U5"] = 5600,
                ["TLZGD416G3200HC16CDC01"] = 3200, ["FLBD532G6000HC38ADC01"] = 6000, ["AX4U32008G16A-ST41"] = 3200, ["AD4U26668G19-SGN"] = 2666,
                ["M378A1K43CB2-CTD"] = null,
                ["F3-8500CL7D-4GBPK"] = null, // old G.Skill DDR3: 8500 is the PC3 rating (1066 MT/s), not MT/s
                ["F3-1600C9D-8GXM"] = 1600,
            };
            foreach (var kv in parts) Assert.True(Part(c, kv.Key) == kv.Value, kv.Key + " -> " + Part(c, kv.Key) + ", expected " + kv.Value);
        }
    }
}
