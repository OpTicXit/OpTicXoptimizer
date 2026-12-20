using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Overclock;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace OpTicX.Engine.Hardware
{
    // Good: already as advised. Check: worth changing. Available: your PC has it (Windows cannot read its value).
    // NotApplicable: your processor, board or kind of PC does not have it. Unknown: could not tell.
    public enum BiosState { Good, Check, Unknown, Available, NotApplicable }

    public class BiosItem
    {
        public string Id { get; set; }
        public LocalizedText Name { get; set; }
        public LocalizedText What { get; set; }
        public LocalizedText Advice { get; set; }
        public LocalizedText Where { get; set; }
        public string Category { get; set; } // cpu | memory | graphics | boot | security | power | usb
        public string Risk { get; set; }     // low | medium | high
        public LocalizedText Benefit { get; set; }
        public LocalizedText Cons { get; set; }
        public LocalizedText Back { get; set; }
        // Regex over the setting names the maker's WMI lists (FirmwareInfo.Settings).
        public string Match { get; set; }
        // Every laptop BIOS shows it (boot, Secure Boot, virtualization, updates): never hidden, even when the list leaves it out.
        public bool Basic { get; set; }
        // Catalog item that does the closest thing from Windows.
        public string Windows { get; set; }
    }

    // Reason: null, or "NotListed" (the maker's list has no such setting) / "LaptopHidden" (no list, and laptops usually hide it).
    public class BiosVerdict
    {
        public BiosState State;
        public string Reason, Setting, Value;
    }

    public class BiosContent
    {
        public List<BiosItem> Items { get; set; } = new List<BiosItem>();

        public static BiosContent Empty => new BiosContent();

        // Missing or invalid file -> empty content, never throws.
        public static BiosContent Load(string file)
        {
            try
            {
                var c = new DeserializerBuilder().WithNamingConvention(HyphenatedNamingConvention.Instance).Build()
                    .Deserialize<BiosContent>(File.ReadAllText(file));
                if (c?.Items == null) return Empty;
                // An item missing any text is dropped: the page would have nothing to show for it.
                c.Items = c.Items.Where(i => i != null && !string.IsNullOrEmpty(i.Id) && new[] { i.Name, i.What, i.Advice, i.Where }.All(t => t != null)).ToList();
                return c;
            }
            catch (Exception) { return Empty; }
        }
    }

    public static class BiosRules
    {
        static readonly System.Text.RegularExpressions.Regex RebarGpu = new System.Text.RegularExpressions.Regex(
            @"RTX\s*(30|40|50)\d\d|RX\s*(6|7|9)\d{3}|\bArc\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        public static BiosState StateOf(string id, FirmwareInfo fw, RamReport ram, DateTime today, HardwareInfo hw = null)
        {
            var cpu = (hw?.Cpu?.Manufacturer ?? "") + " " + (hw?.Cpu?.Name ?? "");
            bool? intel = hw?.Cpu == null ? (bool?)null : cpu.IndexOf("Intel", StringComparison.OrdinalIgnoreCase) >= 0;
            bool? laptop = hw == null ? (bool?)null : hw.IsLaptop;
            // Desktop-only menus: laptop makers lock them.
            BiosState Desktop() => laptop == null ? BiosState.Unknown : laptop.Value ? BiosState.NotApplicable : BiosState.Available;
            BiosState IntelOnly(bool desktopOnly) => intel == null ? BiosState.Unknown : !intel.Value || (desktopOnly && laptop == true) ? BiosState.NotApplicable : BiosState.Available;
            BiosState Has(bool? v) => v == true ? BiosState.Available : v == false ? BiosState.NotApplicable : BiosState.Unknown;
            switch (id)
            {
                case "xmp-expo":
                    if (laptop == true) return BiosState.NotApplicable;
                    if (ram == null) return BiosState.Unknown;
                    return ram.Issues.Contains(RamIssue.BelowRated) || ram.Issues.Contains(RamIssue.BelowPartNumber) ? BiosState.Check : BiosState.Good;
                case "secure-boot": return Flag(fw?.SecureBoot);
                case "uefi": return Flag(fw?.Uefi);
                case "virtualization": return Flag(fw?.Virtualization);
                case "bios-update":
                    if (fw?.BiosDate == null) return BiosState.Unknown;
                    return fw.BiosDate.Value < today.Date.AddYears(-2) ? BiosState.Check : BiosState.Good;
                case "resizable-bar":
                    if (hw == null || hw.Gpus.Count == 0) return BiosState.Unknown;
                    if (!hw.Gpus.Any(g => RebarGpu.IsMatch(g.Name ?? ""))) return BiosState.NotApplicable;
                    return fw?.Uefi == false ? BiosState.Check : BiosState.Available; // needs UEFI
                case "s0ix": return Has(fw?.ModernStandby);
                case "ecc": return fw?.Ecc == true ? BiosState.Good : fw?.Ecc == false ? BiosState.NotApplicable : BiosState.Unknown;
                case "type-c": return Has(fw?.TypeC);
                case "vpro-amt":
                    if (intel == false) return BiosState.NotApplicable;
                    return fw?.Amt == true ? BiosState.Check : fw?.Amt == false ? BiosState.NotApplicable : BiosState.Unknown;
                case "speed-shift": case "efficiency-turbo": return IntelOnly(false);
                case "enhanced-turbo": return IntelOnly(true);
                case "fans": case "pbo-power-limits": case "memory-power-down": case "memory-training": case "spread-spectrum": case "prochot":
                    return Desktop();
                default: return hw?.Cpu == null ? BiosState.Unknown : BiosState.Available; // every current board has it
            }
        }

        public static BiosVerdict Judge(BiosItem item, FirmwareInfo fw, RamReport ram, DateTime today, HardwareInfo hw = null)
        {
            var v = new BiosVerdict { State = StateOf(item.Id, fw, ram, today, hw) };
            if (item.Basic) return v;
            if (fw?.Settings != null && !string.IsNullOrEmpty(item.Match))
            {
                System.Text.RegularExpressions.Regex rx;
                try { rx = new System.Text.RegularExpressions.Regex(item.Match, System.Text.RegularExpressions.RegexOptions.IgnoreCase); }
                catch (ArgumentException) { return v; }
                var hit = fw.Settings.FirstOrDefault(kv => rx.IsMatch(kv.Key));
                if (hit.Key == null) return new BiosVerdict { State = BiosState.NotApplicable, Reason = "NotListed" };
                v.Setting = hit.Key; v.Value = hit.Value;
                // The menu is there although this kind of PC usually hides it.
                if (v.State == BiosState.NotApplicable || v.State == BiosState.Unknown) v.State = BiosState.Available;
                return v;
            }
            if (hw?.IsLaptop == true && (v.State == BiosState.Available || v.State == BiosState.Unknown))
                return new BiosVerdict { State = BiosState.NotApplicable, Reason = "LaptopHidden" };
            return v;
        }

        static BiosState Flag(bool? v) => v == true ? BiosState.Good : v == false ? BiosState.Check : BiosState.Unknown;

        /// <summary>Order on the page: what to change first, what is not for this PC last.</summary>
        public static int Rank(BiosState s) => s == BiosState.Check ? 0 : s == BiosState.Available ? 1 : s == BiosState.Good ? 2 : s == BiosState.Unknown ? 3 : 4;
    }
}
