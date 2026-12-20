using System.Collections.Generic;
using System.IO;
using OpTicX.Engine.Overclock;
using Xunit;

namespace OpTicX.Engine.Tests
{
    public class OverclockAnalysisTests
    {
        static OverclockContent Content(params RamPartPattern[] ram) => new OverclockContent
        {
            UnlockedCpuPatterns = new List<string> { @"\b[0-9]{4,5}KS?F?\b", @"\bRyzen\b" },
            RamPartPatterns = new List<RamPartPattern>(ram)
        };

        static CpuInfo Cpu(string n) => new CpuInfo { Name = n, Manufacturer = "x", Cores = 4, Threads = 8 };

        static RamModule Mod(long gb = 8, int speed = 3200, int conf = 3200, string part = "", int form = 8) => new RamModule
        { CapacityBytes = gb << 30, SmbiosMemoryType = 26, FormFactor = form, Manufacturer = "m", PartNumber = part, SpeedMts = speed, ConfiguredMts = conf };

        static HardwareInfo Hw(bool laptop, params RamModule[] m) => new HardwareInfo { Ram = new List<RamModule>(m), IsLaptop = laptop };

        [Fact] public void Cpu_k_desktop_is_unlocked() =>
            Assert.Equal(CpuVerdict.Unlocked, CpuAnalysis.Analyze(Cpu("Intel(R) Core(TM) i5-12600K"), false, Content()));

        [Fact] public void Cpu_athlon_laptop_is_locked() =>
            Assert.Equal(CpuVerdict.Locked, CpuAnalysis.Analyze(Cpu("AMD Athlon Silver 3050U with Radeon Graphics"), true, Content()));

        [Fact] public void Ryzen_desktop_unlocked_but_laptop_locked()
        {
            var c = Cpu("AMD Ryzen 5 5600X 6-Core Processor");
            Assert.Equal(CpuVerdict.Unlocked, CpuAnalysis.Analyze(c, false, Content()));
            Assert.Equal(CpuVerdict.Locked, CpuAnalysis.Analyze(c, true, Content()));
            Assert.Equal("amd", CpuAnalysis.Platform(c));
            Assert.Equal("intel", CpuAnalysis.Platform(Cpu("Intel(R) Core(TM) i5-12600K")));
            Assert.Null(CpuAnalysis.Platform(Cpu("Weird")));
        }

        [Fact] public void Null_cpu_is_unknown() =>
            Assert.Equal(CpuVerdict.Unknown, CpuAnalysis.Analyze(null, false, Content()));

        // Empty or broken content must not call every CPU locked.
        [Fact] public void No_cpu_patterns_means_unknown()
        {
            Assert.Equal(CpuVerdict.Unknown, CpuAnalysis.Analyze(Cpu("Intel(R) Core(TM) i5-12600K"), false, new OverclockContent()));
            Assert.Equal(CpuVerdict.Locked, CpuAnalysis.Analyze(Cpu("Intel(R) Core(TM) i5-12600K"), true, new OverclockContent())); // laptops stay locked
        }

        [Fact] public void Mixed_check_ignores_modules_that_report_no_speed() =>
            Assert.DoesNotContain(RamIssue.MixedModules, RamAnalysis.Analyze(Hw(false, Mod(8, 3200), Mod(8, 0, 3200)), Content()).Issues);

        [Fact] public void Ram_below_rated_is_reported()
        {
            var r = RamAnalysis.Analyze(Hw(false, Mod(), Mod(speed: 3200, conf: 2133)), Content());
            Assert.Contains(RamIssue.BelowRated, r.Issues);
            Assert.Equal(2133, r.ConfiguredMts);
            Assert.Equal("DDR4", r.TypeName);
        }

        [Fact] public void Ram_part_number_speed_detected()
        {
            var corsair = new RamPartPattern { Brand = "Corsair", Regex = @"\ACMK[0-9]+GX4M[0-9]B(?<mts>[0-9]{4})C[0-9]+\z" };
            var r = RamAnalysis.Analyze(Hw(false, Mod(8, 2133, 2133, "CMK16GX4M2B3200C16"), Mod(8, 2133, 2133, "CMK16GX4M2B3200C16")), Content(corsair));
            Assert.Equal(3200, r.PartNumberMts);
            Assert.Contains(RamIssue.BelowPartNumber, r.Issues);
        }

        [Fact] public void Part_number_multiplier_applies()
        {
            var kingston = new RamPartPattern { Brand = "Kingston", Regex = @"\AKF4(?<mts>[0-9]{2})C", Multiplier = 100 };
            var r = RamAnalysis.Analyze(Hw(false, Mod(8, 3200, 2400, "KF432C16BB/8"), Mod(8, 3200, 2400, "KF432C16BB/8")), Content(kingston));
            Assert.Equal(3200, r.PartNumberMts);
            Assert.Contains(RamIssue.BelowPartNumber, r.Issues);
        }

        [Fact] public void Ram_mixed_and_single_channel()
        {
            Assert.Contains(RamIssue.MixedModules, RamAnalysis.Analyze(Hw(false, Mod(8), Mod(4)), Content()).Issues);
            Assert.Contains(RamIssue.SingleChannelDesktop, RamAnalysis.Analyze(Hw(false, Mod(8)), Content()).Issues);
        }

        static RamModule Slot(string locator, string bank) { var m = Mod(8); m.DeviceLocator = locator; m.BankLabel = bank; return m; }

        [Theory]
        [InlineData("ChannelA-DIMM1", "BANK 0", "A")]
        [InlineData("DIMM 1", "P0 CHANNEL B", "B")]
        [InlineData("DIMM_A2", "BANK 1", "A")]
        [InlineData("B2", "", "B")]
        [InlineData("Controller1-ChannelA-DIMM0", "BANK 0", "1A")]
        [InlineData("DIMM 0", "BANK 0", null)]
        [InlineData("Controller0-DIMM1", "BANK 0", null)]
        [InlineData(null, null, null)]
        public void Ram_channel_read_from_slot_names(string locator, string bank, string expected)
            => Assert.Equal(expected, RamAnalysis.Channel(Slot(locator, bank)));

        [Fact] public void Two_modules_in_one_channel_flagged_only_when_sure()
        {
            Assert.Contains(RamIssue.SameChannel, RamAnalysis.Analyze(Hw(false, Slot("ChannelA-DIMM0", "BANK 0"), Slot("ChannelA-DIMM1", "BANK 1")), Content()).Issues);
            Assert.DoesNotContain(RamIssue.SameChannel, RamAnalysis.Analyze(Hw(false, Slot("ChannelA-DIMM1", "BANK 0"), Slot("ChannelB-DIMM1", "BANK 2")), Content()).Issues);
            Assert.DoesNotContain(RamIssue.SameChannel, RamAnalysis.Analyze(Hw(false, Slot("ChannelA-DIMM1", "BANK 0"), Slot("DIMM 3", "BANK 2")), Content()).Issues);
            Assert.DoesNotContain(RamIssue.SameChannel, RamAnalysis.Analyze(Hw(true, Slot("ChannelA-DIMM0", "BANK 0"), Slot("ChannelA-DIMM1", "BANK 1")), Content()).Issues);
        }

        [Fact] public void Athlon_single_sodimm_laptop_has_no_issues()
        {
            var r = RamAnalysis.Analyze(Hw(true, Mod(4, 2400, 2400, form: 12)), Content());
            Assert.Empty(r.Issues);
        }

        [Fact] public void Content_missing_file_is_empty_and_bad_regex_ignored()
        {
            var e = OverclockContent.Load(Path.Combine(Path.GetTempPath(), "no-such-overclock.yml"));
            Assert.Empty(e.UnlockedCpuPatterns);
            Assert.Empty(e.RamPartPatterns);
            Assert.Empty(e.Guides);

            var f = Path.GetTempFileName();
            try
            {
                File.WriteAllText(f, "unlocked-cpu-patterns:\n  - '(['\n  - 'Ryzen'\nram-part-patterns:\n  - brand: X\n    regex: '(['\nguides:\n  g:\n    es: hola\n    en: hi\n");
                var c = OverclockContent.Load(f);
                Assert.Equal("hi", c.Guides["g"].En);
                Assert.Equal(CpuVerdict.Unlocked, CpuAnalysis.Analyze(Cpu("AMD Ryzen 5"), false, c));
                var r = RamAnalysis.Analyze(Hw(false, Mod(8, 3200, 3200, "ANY"), Mod(8, 3200, 3200, "ANY")), c);
                Assert.Empty(r.Issues);
            }
            finally { File.Delete(f); }
        }
    }
}
