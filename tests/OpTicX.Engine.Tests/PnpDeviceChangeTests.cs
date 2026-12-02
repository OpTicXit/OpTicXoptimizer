using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Win32;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

public class PnpDeviceChangeTests
{
    const string Enum = @"HKLM\SYSTEM\CurrentControlSet\Enum\";
    const string Inst = @"ACPI\PNP0103\0";
    readonly FakeRegistry _reg = new FakeRegistry();
    readonly FakeCommandRunner _run = new FakeCommandRunner();

    PnpDeviceChange Change() => new PnpDeviceChange(Inst, _reg, _run);

    [Fact] public void Key_Values_Scope()
    {
        var c = Change();
        Assert.Equal(@"pnp:ACPI\PNP0103\0", c.Key);
        Assert.Equal("disabled", c.AppliedValue);
        Assert.Equal("enabled", c.DefaultValue);
        Assert.Equal(Scope.Machine, c.Scope);
        Assert.True(c.TargetExists());
    }

    [Fact] public void ReadCurrent_ByConfigFlagsBit()
    {
        Assert.Equal("enabled", Change().ReadCurrent());
        _reg.SetValue(Enum + Inst, "ConfigFlags", 0, RegistryValueKind.DWord);
        Assert.Equal("enabled", Change().ReadCurrent());
        _reg.SetValue(Enum + Inst, "ConfigFlags", 1, RegistryValueKind.DWord);
        Assert.Equal("disabled", Change().ReadCurrent());
        _reg.SetValue(Enum + Inst, "ConfigFlags", 0x21, RegistryValueKind.DWord);
        Assert.Equal("disabled", Change().ReadCurrent());
    }

    [Fact] public void Write_RunsPnputil()
    {
        Change().Write("disabled");
        Change().Write("enabled");
        Assert.Equal(new[] { "/disable-device \"" + Inst + "\"", "/enable-device \"" + Inst + "\"" }, _run.Calls.Select(c => c.Value).ToArray());
        Assert.All(_run.Calls, c => Assert.Equal("pnputil.exe", c.Key));
    }

    [Fact] public void Write_3010_Ok_OtherFailureThrows()
    {
        _run.Default = new CommandResult { ExitCode = 3010, Output = "" };
        Change().Write("disabled");
        _run.Default = new CommandResult { ExitCode = 5, Output = "denied" };
        var ex = Assert.Throws<InvalidOperationException>(() => Change().Write("disabled"));
        Assert.Contains("denied", ex.Message);
        Assert.Throws<ArgumentException>(() => Change().Write("bogus"));
    }

    static TweakDefinition Tweak(params string[] ids) => new TweakDefinition
    {
        Id = "p1", Type = "toggle",
        Changes = new List<ChangeSpec> { new ChangeSpec { PnpDevice = new PnpDeviceSpec { HardwareIds = ids.ToList() } } }
    };

    [Fact] public void ExpandPnpDevice_MatchesHardwareIdSubstring_Sorted()
    {
        _reg.SetValue(Enum + @"ACPI\PNP0103\1", "HardwareID", new[] { @"ACPI\PNP0103", "*PNP0103" }, RegistryValueKind.MultiString);
        _reg.SetValue(Enum + @"ACPI\PNP0103\0", "HardwareID", new[] { @"acpi\pnp0103" }, RegistryValueKind.MultiString);
        _reg.SetValue(Enum + @"PCI\VEN_1\a", "HardwareID", new[] { @"PCI\VEN_8086&DEV_1&CC_0C05" }, RegistryValueKind.MultiString);
        _reg.SetValue(Enum + @"PCI\VEN_2\b", "HardwareID", new[] { @"PCI\VEN_8086&DEV_2&CC_0300" }, RegistryValueKind.MultiString);
        var list = new ChangeFactory(_reg, _run, null).Create(Tweak(@"ACPI\PNP0103", "CC_0C05"));
        Assert.Equal(new[] { @"pnp:ACPI\PNP0103\0", @"pnp:ACPI\PNP0103\1", @"pnp:PCI\VEN_1\a" }, list.Select(c => c.Key).ToArray());
    }

    [Fact] public void ExpandPnpDevice_NoMatch_Empty()
    {
        _reg.SetValue(Enum + @"PCI\VEN_2\b", "HardwareID", new[] { @"PCI\VEN_8086&DEV_2&CC_0300" }, RegistryValueKind.MultiString);
        Assert.Empty(new ChangeFactory(_reg, _run, null).Create(Tweak(@"ACPI\PNP0103")));
    }
}
