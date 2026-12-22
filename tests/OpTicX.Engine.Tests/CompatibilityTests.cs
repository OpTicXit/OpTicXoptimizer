using System;
using System.Collections.Generic;
using System.Linq;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Engine;
using OpTicX.Engine.SystemAccess;
using Microsoft.Win32;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

public class CompatibilityTests
{
    static TweakDefinition Tweak(int? min = null, int? max = null, params string[] conditions) => new TweakDefinition
    {
        Id = "t",
        Windows = new BuildRange { Min = min, Max = max },
        Conditions = new List<string>(conditions)
    };

    static SystemInfo Sys(int build = 22631, bool laptop = false, params string[] gpus) =>
        new SystemInfo(build, laptop, new List<string>(gpus));

    [Fact]
    public void Compatibility_NoHddSystem_OnlyWhenWindowsIsNotOnAHardDrive()
    {
        var t = Tweak(null, null, "no-hdd-system");
        Assert.True(Compatibility.IsCompatible(t, new SystemInfo(22631, false, new List<string>())));
        Assert.False(Compatibility.IsCompatible(t, new SystemInfo(22631, false, new List<string>()) { SystemOnHdd = true }));
    }

    [Fact]
    public void Failing_NamesTheConditionThatIsNotMet()
    {
        Assert.Null(Compatibility.Failing(Tweak(19045, null, "laptop-warn"), Sys()));
        Assert.Equal("nvidia", Compatibility.Failing(Tweak(19045, null, "laptop-warn", "nvidia"), Sys(gpus: "amd")));
        Assert.Equal("windows", Compatibility.Failing(Tweak(26100, null, "nvidia"), Sys(gpus: "amd")));
        Assert.Equal("ram-min-16", Compatibility.Failing(Tweak(19045, null, "ram-min-16"), Sys()));
        Assert.Throws<ArgumentException>(() => Compatibility.Failing(Tweak(19045, null, "nvidia", "nope"), Sys(gpus: "amd"))); // unknown ones are never hidden by one that fails first
    }

    [Fact] public void Compatibility_TamperOff()
    {
        var t = Tweak(null, null, "tamper-off");
        Assert.False(Compatibility.IsCompatible(t, new SystemInfo(22631, false, new List<string>(), true)));
        Assert.True(Compatibility.IsCompatible(t, new SystemInfo(22631, false, new List<string>(), false)));
    }

    // Detect and "Refresh" see Tamper Protection switched off by hand without restarting the app.
    [Fact] public void TamperOff_ReadOnEveryCheck()
    {
        var t = Tweak(null, null, "tamper-off");
        var on = true;
        var s = new SystemInfo(22631, false, new List<string>(), () => on);
        Assert.False(Compatibility.IsCompatible(t, s));
        on = false;
        Assert.True(Compatibility.IsCompatible(t, s));
    }

    [Fact] public void TamperOff_UnreadableMeansOn()
    {
        const string P = @"HKLM\SOFTWARE\Microsoft\Windows Defender\Features";
        var r = new FakeRegistry();
        Assert.True(SystemInfo.ReadTamperOn(r));                      // absent
        r.SetValue(P, "TamperProtection", 5, RegistryValueKind.DWord);
        Assert.True(SystemInfo.ReadTamperOn(r));
        r.SetValue(P, "TamperProtection", 4, RegistryValueKind.DWord);
        Assert.False(SystemInfo.ReadTamperOn(r));
        r.SetValue(P, "TamperProtection", 0, RegistryValueKind.DWord);
        Assert.False(SystemInfo.ReadTamperOn(r));
        r.SetValue(P, "TamperProtection", 4, RegistryValueKind.DWord);
        r.Denied.Add(P);                                              // read fails
        Assert.True(SystemInfo.ReadTamperOn(r));
    }

    [Fact] public void BuildBelowMin_Incompatible() => Assert.False(Compatibility.IsCompatible(Tweak(22631), Sys(19045)));
    [Fact] public void BuildAboveMax_Incompatible() => Assert.False(Compatibility.IsCompatible(Tweak(null, 22631), Sys(26100)));
    [Fact] public void BuildInRange_Compatible() => Assert.True(Compatibility.IsCompatible(Tweak(19045, 26100), Sys(22631)));
    [Fact] public void NullWindows_Compatible() => Assert.True(Compatibility.IsCompatible(new TweakDefinition(), Sys()));
    [Fact] public void DesktopOnly_OnLaptop_Incompatible() => Assert.False(Compatibility.IsCompatible(Tweak(null, null, "desktop-only"), Sys(laptop: true)));
    [Fact] public void DesktopOnly_OnDesktop_Compatible() => Assert.True(Compatibility.IsCompatible(Tweak(null, null, "desktop-only"), Sys()));
    [Fact] public void Nvidia_WithoutNvidia_Incompatible() => Assert.False(Compatibility.IsCompatible(Tweak(null, null, "nvidia"), Sys(gpus: "amd")));
    [Fact] public void Nvidia_WithNvidia_Compatible() => Assert.True(Compatibility.IsCompatible(Tweak(null, null, "nvidia"), Sys(gpus: new[] { "intel", "nvidia" })));

    [Fact]
    public void LaptopWarn_StillCompatible_AndNeedsWarning()
    {
        var t = Tweak(null, null, "laptop-warn");
        Assert.True(Compatibility.IsCompatible(t, Sys(laptop: true)));
        Assert.True(Compatibility.NeedsLaptopWarning(t, Sys(laptop: true)));
        Assert.False(Compatibility.NeedsLaptopWarning(t, Sys()));
    }

    static SystemInfo SysRam(double gb) => new SystemInfo(22631, false, new List<string>(), true, (long)(gb * (1L << 30)));

    [Fact] public void RamMin_condition_rounds_to_gb()
    {
        Assert.True(Compatibility.IsCompatible(Tweak(null, null, "ram-min-16"), SysRam(15.9)));
        Assert.False(Compatibility.IsCompatible(Tweak(null, null, "ram-min-16"), SysRam(7.8)));
        Assert.False(Compatibility.IsCompatible(Tweak(null, null, "ram-min-16"), SysRam(0)));
        Assert.False(Compatibility.IsCompatible(Tweak(null, null, "ram-min-16"), Sys()));
    }

    [Fact] public void Validator_accepts_ram_min_and_rejects_bad_forms()
    {
        Func<string, TweakDefinition> t = c => new TweakDefinition
        {
            Id = "x", Group = "g", Category = "c", Risk = "low", Type = "action", Conditions = new List<string> { c },
            Name = new LocalizedText { Es = "a", En = "a" }, Does = new LocalizedText { Es = "a", En = "a" }, Profiles = new List<string>()
        };
        Func<string, bool> hasCondErr = c =>
            CatalogValidator.Validate(new Catalog { Tweaks = new List<TweakDefinition> { t(c) } }).Any(e => e.Contains("condition"));
        Assert.False(hasCondErr("ram-min-16"));
        foreach (var bad in new[] { "ram-min-", "ram-min-x", "ram-min-16\n", "ram-min-12345" }) Assert.True(hasCondErr(bad), bad);
    }

    // A PC that uses a printer, Bluetooth, a work account or Remote Desktop keeps the service behind it.
    [Fact] public void UsageConditions_FollowWhatThePcUses()
    {
        Func<OpTicX.Engine.Tools.ServiceNeeds, SystemInfo> sys = n => new SystemInfo(22631, false, new List<string>()) { Needs = n };
        var none = new OpTicX.Engine.Tools.ServiceNeeds();
        var all = new OpTicX.Engine.Tools.ServiceNeeds { Printer = true, Bluetooth = true, Work = true, Remote = true };
        foreach (var c in new[] { "no-printer", "no-bluetooth", "no-work", "no-remote" })
        {
            Assert.True(Compatibility.IsCompatible(Tweak(null, null, c), sys(none)), c);
            Assert.False(Compatibility.IsCompatible(Tweak(null, null, c), sys(all)), c);
            Assert.True(Compatibility.IsCompatible(Tweak(null, null, c), Sys()), c); // not checked (tests, old callers)
        }
        Assert.False(Compatibility.IsCompatible(Tweak(null, null, "no-printer"), sys(new OpTicX.Engine.Tools.ServiceNeeds { Printer = true })));
        Assert.True(Compatibility.IsCompatible(Tweak(null, null, "no-printer"), sys(new OpTicX.Engine.Tools.ServiceNeeds { Bluetooth = true })));
    }

    [Fact] public void Catalog_UsageDependentServices_CheckTheUse()
    {
        var dir = new System.IO.DirectoryInfo(System.IO.Directory.GetCurrentDirectory());
        while (dir != null && !System.IO.File.Exists(System.IO.Path.Combine(dir.FullName, "OpTicX.sln"))) dir = dir.Parent;
        var cat = CatalogLoader.LoadFromDirectory(System.IO.Path.Combine(dir.FullName, "catalog"));
        Assert.Contains("no-printer", cat.Tweaks.Single(t => t.Id == "print-spooler-off").Conditions);
        Assert.Contains("no-work", cat.Tweaks.Single(t => t.Id == "wsearch-off").Conditions);
        Assert.Contains("no-work", cat.Tweaks.Single(t => t.Id == "services-unused-off").Conditions);
    }

    [Fact] public void UnknownCondition_Throws() =>
        Assert.Throws<ArgumentException>(() => Compatibility.IsCompatible(Tweak(null, null, "nvdia"), Sys()));

    [Fact] public void UnknownCondition_WithOutOfRangeBuild_StillThrows() =>
        Assert.Throws<ArgumentException>(() => Compatibility.IsCompatible(Tweak(30000, null, "nvdia"), Sys(19045)));

    [Fact] public void Vendor_MatchIsCaseInsensitive() =>
        Assert.True(Compatibility.IsCompatible(Tweak(null, null, "nvidia"), Sys(gpus: "NVIDIA")));

    [Fact] public void Detect_ReadsBuild() => Assert.True(SystemInfo.Detect().Build > 0);

    [Theory]
    [InlineData("NVIDIA GeForce RTX 4070", "nvidia")]
    [InlineData("AMD Radeon RX 7800", "amd")]
    [InlineData("Radeon Graphics", "amd")]
    [InlineData("Intel(R) UHD Graphics", "intel")]
    public void VendorOf_Matches(string name, string vendor) => Assert.Equal(vendor, SystemInfo.VendorOf(name));
}
