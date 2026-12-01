using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;
using OpTicX.Engine.Backup;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Engine;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

public class DeviceChangeTests : IDisposable
{
    const string Enum = @"HKLM\SYSTEM\CurrentControlSet\Enum\";
    const string A = @"USB\VID_1&PID_1\a1", B = @"USB\VID_2&PID_2\b2", C = @"USB\VID_3&PID_3\c3";
    readonly string _dir = Path.Combine(Path.GetTempPath(), "opticx-dev-" + Guid.NewGuid().ToString("N"));
    readonly FakeRegistry _reg = new FakeRegistry();

    public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

    void Instance(string inst, string service) =>
        _reg.SetValue(Enum + inst, "Service", service, RegistryValueKind.String);

    void Setup() { Instance(A, "HidUsb"); Instance(B, "usbhub"); Instance(C, "HIDUSB"); }

    static TweakDefinition Tweak(string kind = "dword", string applied = "0", string def = "1") => new TweakDefinition
    {
        Id = "d1", Type = "toggle",
        Changes = new List<ChangeSpec> { new ChangeSpec { Device = new DeviceSpec {
            Enumerator = "USB", Services = new List<string> { "hidusb" }, Subkey = @"Device Parameters",
            Name = "EnhancedPowerManagementEnabled", Kind = kind, Applied = applied, Default = def } } }
    };

    ChangeFactory Factory() => new ChangeFactory(_reg, null, null);
    TweakEngine Engine() => new TweakEngine(new BackupStore(Path.Combine(_dir, "m.json"), Path.Combine(_dir, "u.json")),
        t => Factory().Create(t), t => true, s => { }, () => false);

    [Fact] public void Expand_MatchesServicesCaseInsensitive_OneChangePerInstance()
    {
        Setup();
        var keys = Factory().Create(Tweak()).Select(c => c.Key).ToList();
        Assert.Equal(new[] {
            @"device:" + A + @"\Device Parameters\EnhancedPowerManagementEnabled",
            @"device:" + C + @"\Device Parameters\EnhancedPowerManagementEnabled" }, keys);
        Assert.All(Factory().Create(Tweak()), c => Assert.Equal(Scope.Machine, c.Scope));
    }

    [Fact] public void NoMatchingDevice_NoChanges_TweakNotCompatible()
    {
        Instance(B, "usbhub");
        Assert.Equal(TweakState.NotCompatible, Engine().Detect(Tweak()));
    }

    [Fact] public void Apply_WritesEach_Revert_RestoresEachOriginal()
    {
        Setup();
        var pa = Enum + A + @"\Device Parameters"; var pc = Enum + C + @"\Device Parameters";
        _reg.SetValue(pa, "EnhancedPowerManagementEnabled", 1, RegistryValueKind.DWord);
        var e = Engine(); var t = Tweak();
        Assert.True(e.Apply(t));
        Assert.Equal(0, _reg.GetValue(pa, "EnhancedPowerManagementEnabled"));
        Assert.Equal(0, _reg.GetValue(pc, "EnhancedPowerManagementEnabled"));
        e.Revert(t);
        Assert.Equal(1, _reg.GetValue(pa, "EnhancedPowerManagementEnabled"));
        Assert.Null(_reg.GetValue(pc, "EnhancedPowerManagementEnabled"));
    }

    [Fact] public void Revert_RestoresZeroAndAbsent()
    {
        Setup();
        var pa = Enum + A + @"\Device Parameters"; var pc = Enum + C + @"\Device Parameters";
        _reg.SetValue(pa, "EnhancedPowerManagementEnabled", 0, RegistryValueKind.DWord);
        var e = Engine(); var t = Tweak(applied: "1", def: "0");
        e.Apply(t);
        Assert.Equal(1, _reg.GetValue(pa, "EnhancedPowerManagementEnabled"));
        Assert.Equal(1, _reg.GetValue(pc, "EnhancedPowerManagementEnabled"));
        e.Revert(t);
        Assert.Equal(0, _reg.GetValue(pa, "EnhancedPowerManagementEnabled"));
        Assert.Null(_reg.GetValue(pc, "EnhancedPowerManagementEnabled"));
    }

    [Fact] public void DeviceAddedAfterApply_Partial_RevertLeavesNewDeviceUntouched()
    {
        Instance(A, "HidUsb");
        var e = Engine(); var t = Tweak();
        e.Apply(t);
        Instance(C, "HidUsb");
        var pc = Enum + C + @"\Device Parameters";
        Assert.Equal(TweakState.Partial, e.Detect(t));
        e.Revert(t);
        Assert.Null(_reg.GetValue(Enum + A + @"\Device Parameters", "EnhancedPowerManagementEnabled"));
        Assert.Null(_reg.GetValue(pc, "EnhancedPowerManagementEnabled"));
        Assert.Null(_reg.GetValue(pc, "Other"));
    }

    [Fact] public void Binary_ReadsLowerHex_WritesBytes()
    {
        Instance(A, "HidUsb");
        var p = Enum + A + @"\Device Parameters";
        var c = Factory().Create(Tweak("binary", "04", "00")).Single();
        Assert.Equal("<absent>", c.ReadCurrent());
        c.Write("04");
        Assert.Equal(new byte[] { 4 }, (byte[])_reg.GetValue(p, "EnhancedPowerManagementEnabled"));
        Assert.Equal(RegistryValueKind.Binary, _reg.GetValueKind(p, "EnhancedPowerManagementEnabled"));
        Assert.Equal("04", c.ReadCurrent());
        _reg.SetValue(p, "EnhancedPowerManagementEnabled", new byte[] { 0xAB, 0x01 }, RegistryValueKind.Binary);
        Assert.Equal("ab01", c.ReadCurrent());
    }
}
