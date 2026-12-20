using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace OpTicX.Engine.Overclock
{
    public enum RamIssue { BelowRated, BelowPartNumber, MixedModules, SingleChannelDesktop, SameChannel }

    public class RamReport
    {
        public List<RamIssue> Issues { get; set; } = new List<RamIssue>();
        public int? PartNumberMts { get; set; }
        public int ConfiguredMts { get; set; }
        public string TypeName { get; set; }
    }

    public static class RamAnalysis
    {
        public static RamReport Analyze(HardwareInfo hw, OverclockContent c)
        {
            var rep = new RamReport();
            var ram = hw?.Ram ?? new List<RamModule>();
            if (ram.Count == 0) return rep;

            var conf = ram.Where(m => m.ConfiguredMts > 0).Select(m => m.ConfiguredMts).ToList();
            rep.ConfiguredMts = conf.Count == 0 ? 0 : conf.Min();
            switch (ram[0].SmbiosMemoryType)
            {
                case 24: rep.TypeName = "DDR3"; break;
                case 26: rep.TypeName = "DDR4"; break;
                case 34: rep.TypeName = "DDR5"; break;
            }

            var parts = ram.Select(m => PartMts(m.PartNumber, c)).Where(v => v.HasValue).ToList();
            if (parts.Count > 0) rep.PartNumberMts = parts.Min();

            if (ram.Any(m => m.SpeedMts > 0 && m.ConfiguredMts > 0 && m.ConfiguredMts < m.SpeedMts)) rep.Issues.Add(RamIssue.BelowRated);
            if (rep.PartNumberMts.HasValue && rep.ConfiguredMts > 0 && rep.PartNumberMts.Value > rep.ConfiguredMts) rep.Issues.Add(RamIssue.BelowPartNumber);
            if (ram.Select(m => m.CapacityBytes).Distinct().Count() > 1 || ram.Where(m => m.SpeedMts > 0).Select(m => m.SpeedMts).Distinct().Count() > 1) rep.Issues.Add(RamIssue.MixedModules);
            if (ram.Count == 1 && !hw.IsLaptop) rep.Issues.Add(RamIssue.SingleChannelDesktop);
            var ch = ram.Select(Channel).ToList();
            if (ram.Count >= 2 && !hw.IsLaptop && ch.All(x => x != null) && ch.Distinct().Count() == 1) rep.Issues.Add(RamIssue.SameChannel);
            return rep;
        }

        // Controller plus channel letter from the slot names, or null when the board does not say (DIMM 0, BANK 0, Controller0-DIMM1).
        public static string Channel(RamModule m)
        {
            var bank = (m.BankLabel ?? "").ToUpperInvariant();
            var slot = (m.DeviceLocator ?? "").ToUpperInvariant().Trim();
            var all = bank + " " + slot;
            var ctrl = Regex.Match(all, @"CONTROLLER\s*(\d)").Groups[1].Value;
            var c = Regex.Match(all, @"CHANNEL\s*-?\s*([A-H])(?![A-Z])");
            if (!c.Success) c = Regex.Match(slot, @"\A(?:DIMM[\s_-]*)?([A-H])[\s_-]?\d\z");
            return c.Success ? ctrl + c.Groups[1].Value : null;
        }

        // First pattern that matches wins; invalid patterns are skipped.
        static int? PartMts(string part, OverclockContent c)
        {
            if (string.IsNullOrEmpty(part)) return null;
            foreach (var p in c.RamPartPatterns)
                try
                {
                    var m = Regex.Match(part, p.Regex, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                    if (!m.Success) continue;
                    if (int.TryParse(m.Groups["mts"].Value, out var v) && v > 0) return v * (p.Multiplier > 0 ? p.Multiplier : 1);
                    return null;
                }
                catch (ArgumentException) { }
            return null;
        }
    }
}
