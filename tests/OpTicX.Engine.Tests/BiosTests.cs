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
