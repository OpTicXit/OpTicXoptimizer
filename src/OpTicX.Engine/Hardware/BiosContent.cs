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
    public enum BiosState { Good, Check, Unknown }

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
        public static BiosState StateOf(string id, FirmwareInfo fw, RamReport ram, DateTime today)
        {
            switch (id)
            {
                case "xmp-expo":
                    if (ram == null) return BiosState.Unknown;
                    return ram.Issues.Contains(RamIssue.BelowRated) || ram.Issues.Contains(RamIssue.BelowPartNumber) ? BiosState.Check : BiosState.Good;
                case "secure-boot": return Flag(fw?.SecureBoot);
                case "uefi": return Flag(fw?.Uefi);
                case "virtualization": return Flag(fw?.Virtualization);
                case "bios-update":
                    if (fw?.BiosDate == null) return BiosState.Unknown;
                    return fw.BiosDate.Value < today.Date.AddYears(-2) ? BiosState.Check : BiosState.Good;
                default: return BiosState.Unknown;
            }
        }

        static BiosState Flag(bool? v) => v == true ? BiosState.Good : v == false ? BiosState.Check : BiosState.Unknown;
    }
}
