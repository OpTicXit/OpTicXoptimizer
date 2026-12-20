using System;
using System.IO;
using System.Linq;
using Microsoft.Win32;
using OpTicX.Engine.Hardware;
using OpTicX.Engine.Overclock;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

public class BiosTests
{
    static readonly DateTime Today = new DateTime(2026, 12, 7);

    [Fact] public void Firmware_ParseWmiDate()
    {
        Assert.Equal(new DateTime(2024, 3, 15), FirmwareInfo.ParseWmiDate("20240315000000.000000+000"));
        Assert.Null(FirmwareInfo.ParseWmiDate(""));
        Assert.Null(FirmwareInfo.ParseWmiDate(null));
        Assert.Null(FirmwareInfo.ParseWmiDate("abc"));
        Assert.Null(FirmwareInfo.ParseWmiDate("2024ab15xxxx"));
    }

    static HardwareInfo Hw(string cpu, bool laptop, params string[] gpus) => new HardwareInfo
    {
        Cpu = new CpuInfo { Name = cpu, Manufacturer = cpu.StartsWith("Intel") ? "GenuineIntel" : "AuthenticAMD" }, IsLaptop = laptop,
        Gpus = gpus.Select(g => new GpuInfo { Name = g }).ToList(),
    };

    [Fact] public void Bios_StateOf_FromHardware()
    {
        var athlonLaptop = Hw("AMD Athlon Silver 3050U", true, "AMD Radeon(TM) Graphics");
        var intelDesktop = Hw("Intel Core i5-12600K", false, "NVIDIA GeForce RTX 3060");
        Assert.Equal(BiosState.NotApplicable, BiosRules.StateOf("speed-shift", null, null, Today, athlonLaptop));
        Assert.Equal(BiosState.Available, BiosRules.StateOf("speed-shift", null, null, Today, intelDesktop));
        Assert.Equal(BiosState.NotApplicable, BiosRules.StateOf("enhanced-turbo", null, null, Today, Hw("Intel Core i5-1235U", true)));
        Assert.Equal(BiosState.NotApplicable, BiosRules.StateOf("fans", null, null, Today, athlonLaptop));
        Assert.Equal(BiosState.Available, BiosRules.StateOf("fans", null, null, Today, intelDesktop));
        Assert.Equal(BiosState.NotApplicable, BiosRules.StateOf("xmp-expo", null, null, Today, athlonLaptop));
        Assert.Equal(BiosState.NotApplicable, BiosRules.StateOf("resizable-bar", null, null, Today, athlonLaptop));
        Assert.Equal(BiosState.Available, BiosRules.StateOf("resizable-bar", new FirmwareInfo { Uefi = true }, null, Today, intelDesktop));
        Assert.Equal(BiosState.Check, BiosRules.StateOf("resizable-bar", new FirmwareInfo { Uefi = false }, null, Today, intelDesktop));
        Assert.Equal(BiosState.Available, BiosRules.StateOf("resizable-bar", null, null, Today, Hw("AMD Ryzen 5 5600", false, "AMD Radeon RX 6600")));
        Assert.Equal(BiosState.NotApplicable, BiosRules.StateOf("vpro-amt", new FirmwareInfo { Amt = true }, null, Today, athlonLaptop));
        Assert.Equal(BiosState.Check, BiosRules.StateOf("vpro-amt", new FirmwareInfo { Amt = true }, null, Today, intelDesktop));
        Assert.Equal(BiosState.Available, BiosRules.StateOf("s0ix", new FirmwareInfo { ModernStandby = true }, null, Today, athlonLaptop));
        Assert.Equal(BiosState.NotApplicable, BiosRules.StateOf("s0ix", new FirmwareInfo { ModernStandby = false }, null, Today, athlonLaptop));
        Assert.Equal(BiosState.Good, BiosRules.StateOf("ecc", new FirmwareInfo { Ecc = true }, null, Today, intelDesktop));
        Assert.Equal(BiosState.NotApplicable, BiosRules.StateOf("type-c", new FirmwareInfo { TypeC = false }, null, Today, intelDesktop));
        Assert.Equal(BiosState.Available, BiosRules.StateOf("c-states", null, null, Today, athlonLaptop));
        Assert.Equal(BiosState.Unknown, BiosRules.StateOf("c-states", null, null, Today));
    }

    [Fact] public void Bios_StateOf_Rules()
    {
        var below = new RamReport(); below.Issues.Add(RamIssue.BelowRated);
        var part = new RamReport(); part.Issues.Add(RamIssue.BelowPartNumber);
        var mixed = new RamReport(); mixed.Issues.Add(RamIssue.MixedModules);
        Assert.Equal(BiosState.Check, BiosRules.StateOf("xmp-expo", null, below, Today));
        Assert.Equal(BiosState.Check, BiosRules.StateOf("xmp-expo", null, part, Today));
        Assert.Equal(BiosState.Good, BiosRules.StateOf("xmp-expo", null, mixed, Today));
        Assert.Equal(BiosState.Unknown, BiosRules.StateOf("xmp-expo", null, null, Today));

        foreach (var id in new[] { "secure-boot", "uefi", "virtualization" })
        {
            FirmwareInfo F(bool? v) => id == "secure-boot" ? new FirmwareInfo { SecureBoot = v } : id == "uefi" ? new FirmwareInfo { Uefi = v } : new FirmwareInfo { Virtualization = v };
            Assert.Equal(BiosState.Good, BiosRules.StateOf(id, F(true), null, Today));
            Assert.Equal(BiosState.Check, BiosRules.StateOf(id, F(false), null, Today));
            Assert.Equal(BiosState.Unknown, BiosRules.StateOf(id, F(null), null, Today));
            Assert.Equal(BiosState.Unknown, BiosRules.StateOf(id, null, null, Today));
        }

        Assert.Equal(BiosState.Unknown, BiosRules.StateOf("bios-update", new FirmwareInfo(), null, Today));
        Assert.Equal(BiosState.Good, BiosRules.StateOf("bios-update", new FirmwareInfo { BiosDate = new DateTime(2024, 12, 7) }, null, Today));
        Assert.Equal(BiosState.Check, BiosRules.StateOf("bios-update", new FirmwareInfo { BiosDate = new DateTime(2024, 12, 6) }, null, Today));
        Assert.Equal(BiosState.Unknown, BiosRules.StateOf("resizable-bar", new FirmwareInfo { Uefi = true }, null, Today));
    }

    [Fact] public void BiosContent_Real_LoadsItems_WithEsAndEn()
    {
        var root = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (root != null && !File.Exists(Path.Combine(root.FullName, "OpTicX.sln"))) root = root.Parent;
        var c = BiosContent.Load(Path.Combine(root.FullName, "catalog-notes", "bios.yml"));
        Assert.Equal(new[] { "xmp-expo", "secure-boot", "uefi", "virtualization", "resizable-bar", "bios-update" }, c.Items.Take(6).Select(i => i.Id).ToArray());
        Assert.Equal(36, c.Items.Count);
        Assert.Equal(36, c.Items.Select(i => i.Id).Distinct().Count());
        Assert.All(c.Items, i => { Assert.Contains(i.Category, new[] { "cpu", "memory", "graphics", "boot", "security", "power", "usb" }); Assert.Contains(i.Risk, new[] { "low", "medium", "high" }); });
        Assert.StartsWith("NO lo apagues", c.Items.Single(i => i.Id == "legacy-usb").Advice.Es);
        foreach (var i in c.Items)
            foreach (var t in new[] { i.Name, i.What, i.Advice, i.Where, i.Benefit, i.Cons, i.Back })
            {
                Assert.NotNull(t);
                Assert.False(string.IsNullOrWhiteSpace(t.Es), i.Id);
                Assert.False(string.IsNullOrWhiteSpace(t.En), i.Id);
            }
    }

    static BiosContent Real()
    {
        var root = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (root != null && !File.Exists(Path.Combine(root.FullName, "OpTicX.sln"))) root = root.Parent;
        return BiosContent.Load(Path.Combine(root.FullName, "catalog-notes", "bios.yml"));
    }

    // Part of what an HP Victus 15 (AMI F.34) lists through HP_BIOSSetting.
    static readonly System.Collections.Generic.Dictionary<string, string> Victus = new System.Collections.Generic.Dictionary<string, string>
    {
        ["Fan Always On"] = "Enable", ["Action Keys Mode"] = "Disable", ["Network Boot"] = "Disable", ["Secure Boot"] = "Disable",
        ["TPM State"] = "Enable", ["USB Boot"] = "Enable", ["Adaptive Battery Extender"] = "Enable", ["Hyper-Threading"] = "Enable",
        ["Legacy Boot Order"] = "", ["UEFI Boot Order"] = "", ["SATA Emulation"] = "AHCI",
    };

    [Fact] public void Bios_Judge_UsesTheMakersList()
    {
        var c = Real();
        var fw = new FirmwareInfo { Uefi = true, Virtualization = true, Settings = Victus };
        var hw = Hw("AMD Ryzen 5 7535HS", true, "NVIDIA GeForce RTX 2050");
        BiosVerdict J(string id) => BiosRules.Judge(c.Items.Single(i => i.Id == id), fw, null, Today, hw);
        // Listed: shown with its real name and value, even on a laptop.
        Assert.Equal(BiosState.Available, J("fans").State);
        Assert.Equal("Fan Always On", J("fans").Setting); Assert.Equal("Enable", J("fans").Value);
        // Not listed: not in this BIOS.
        foreach (var id in new[] { "c-states", "aspm", "prefetchers", "pbo-power-limits", "xmp-expo", "wake-events", "debug-interfaces" })
            Assert.Equal("NotListed", J(id).Reason);
        // Basic ones keep their own state, listed or not (the Victus list leaves virtualization out).
        Assert.Equal(BiosState.Good, J("virtualization").State); Assert.Null(J("virtualization").Reason);
        Assert.Equal(BiosState.Check, BiosRules.Judge(c.Items.Single(i => i.Id == "secure-boot"), new FirmwareInfo { SecureBoot = false, Settings = Victus }, null, Today, hw).State);
    }

    [Fact] public void Bios_Judge_LaptopWithoutList_HidesAllButTheBasics()
    {
        var c = Real();
        var hw = Hw("Intel Core i5-12450H", true, "NVIDIA GeForce RTX 3050 Laptop GPU");
        var fw = new FirmwareInfo { Uefi = true };
        Assert.Equal("LaptopHidden", BiosRules.Judge(c.Items.Single(i => i.Id == "c-states"), fw, null, Today, hw).Reason);
        Assert.Equal("LaptopHidden", BiosRules.Judge(c.Items.Single(i => i.Id == "speed-shift"), fw, null, Today, hw).Reason);
        Assert.Null(BiosRules.Judge(c.Items.Single(i => i.Id == "uefi"), fw, null, Today, hw).Reason);
        // A desktop without a list keeps the general rules.
        Assert.Null(BiosRules.Judge(c.Items.Single(i => i.Id == "c-states"), fw, null, Today, Hw("Intel Core i5-12600K", false)).Reason);
        // Every item either is basic or has a pattern that compiles; Windows links point at real catalog items.
        Assert.All(c.Items, i => { Assert.True(i.Basic || !string.IsNullOrEmpty(i.Match), i.Id); if (i.Match != null) new System.Text.RegularExpressions.Regex(i.Match); });
        var root = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (!File.Exists(Path.Combine(root.FullName, "OpTicX.sln"))) root = root.Parent;
        Assert.All(c.Items.Where(i => i.Windows != null), i => Assert.True(File.Exists(Path.Combine(root.FullName, "catalog", "power", i.Windows + ".yml")), i.Windows));
    }

    [Fact] public void BiosContent_ItemWithMissingText_IsDropped()
    {
        var f = Path.Combine(Path.GetTempPath(), "bios-" + Guid.NewGuid() + ".yml");
        File.WriteAllText(f, string.Join("\n", "items:", "  - id: a", "    name: { es: n, en: n }", "    what: { es: w, en: w }", "    advice: { es: a, en: a }",
            "    where: { es: x, en: x }", "  - id: b", "    name: { es: n, en: n }"));
        try { Assert.Equal(new[] { "a" }, BiosContent.Load(f).Items.Select(i => i.Id).ToArray()); } finally { File.Delete(f); }
    }

    [Fact] public void BiosContent_MissingFile_IsEmpty()
    {
        Assert.Empty(BiosContent.Load(Path.Combine(Path.GetTempPath(), "nope-" + Guid.NewGuid() + ".yml")).Items);
    }

    [Fact] public void WindowsFirmwareSource_ReadsRegistryFlags()
    {
        var reg = new FakeRegistry();
        var src = new WindowsFirmwareSource(reg);
        var f = new FirmwareInfo();
        src.ReadFlags(f);
        Assert.Null(f.SecureBoot); Assert.Null(f.Uefi);
        reg.SetValue(WindowsFirmwareSource.SecureBootKey, "UEFISecureBootEnabled", 1, RegistryValueKind.DWord);
        reg.SetValue(WindowsFirmwareSource.ControlKey, "PEFirmwareType", 2, RegistryValueKind.DWord);
        src.ReadFlags(f);
        Assert.True(f.SecureBoot); Assert.True(f.Uefi);
        reg.SetValue(WindowsFirmwareSource.SecureBootKey, "UEFISecureBootEnabled", 0, RegistryValueKind.DWord);
        reg.SetValue(WindowsFirmwareSource.ControlKey, "PEFirmwareType", 1, RegistryValueKind.DWord);
        src.ReadFlags(f);
        Assert.False(f.SecureBoot); Assert.False(f.Uefi);
        reg.SetValue(WindowsFirmwareSource.ControlKey, "PEFirmwareType", 7, RegistryValueKind.DWord);
        src.ReadFlags(f);
        Assert.Null(f.Uefi);
    }
}
