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

    [Fact] public void Device_text_values_round_trip()
    {
        Setup();
        var path = Enum + A + @"\Device Parameters";
        _reg.SetValue(path, "EnhancedPowerManagementEnabled", "1", RegistryValueKind.String);
        var c = Factory().Create(Tweak("string")).Single(x => x.Key.Contains(A));
        Assert.Equal("1", c.ReadCurrent()); c.Write("0");
        Assert.Equal("0", c.ReadCurrent()); Assert.Equal(RegistryValueKind.String, _reg.GetValueKind(path, "EnhancedPowerManagementEnabled"));
    }

    [Fact] public void Device_ClassGuidFilter_DriverTarget()
    {
        const string Net = "{4d36e972-e325-11ce-bfc1-08002be10318}", P1 = @"PCI\VEN_1\n1", P2 = @"PCI\VEN_2\o2";
        _reg.SetValue(Enum + P1, "ClassGUID", Net.ToUpperInvariant(), RegistryValueKind.String);
        _reg.SetValue(Enum + P1, "Driver", Net + @"\0001", RegistryValueKind.String);
        _reg.SetValue(Enum + P2, "ClassGUID", "{other}", RegistryValueKind.String);
        _reg.SetValue(Enum + P2, "Driver", @"{other}\0002", RegistryValueKind.String);
        var t = new TweakDefinition { Id = "d2", Type = "toggle", Changes = new List<ChangeSpec> { new ChangeSpec { Device = new DeviceSpec {
            Enumerator = "PCI", ClassGuid = Net, Target = "driver", Name = "PnPCapabilities", Kind = "dword", Applied = "24", Default = "<absent>" } } } };
        Assert.Single(Factory().Create(t));
        Engine().Apply(t);
        Assert.Equal(24, _reg.GetValue(@"HKLM\SYSTEM\CurrentControlSet\Control\Class\" + Net + @"\0001", "PnPCapabilities"));
    }

    [Fact] public void ExpandDevice_OnlyIfPresent_SkipsAbsentValue()
    {
        const string Net = "{4d36e972-e325-11ce-bfc1-08002be10318}", P1 = @"PCI\VEN_1\n1", P2 = @"PCI\VEN_2\n2";
        foreach (var (p, drv) in new[] { (P1, @"\0001"), (P2, @"\0002") })
        {
            _reg.SetValue(Enum + p, "ClassGUID", Net, RegistryValueKind.String);
            _reg.SetValue(Enum + p, "Driver", Net + drv, RegistryValueKind.String);
        }
        _reg.SetValue(@"HKLM\SYSTEM\CurrentControlSet\Control\Class\" + Net + @"\0001", "DMACoalescing", 1, RegistryValueKind.DWord);
        var t = new TweakDefinition { Id = "d3", Type = "toggle", Changes = new List<ChangeSpec> { new ChangeSpec { Device = new DeviceSpec {
            Enumerator = "PCI", ClassGuid = Net, Target = "driver", Name = "DMACoalescing", Kind = "dword", Applied = "0", Default = "<absent>", OnlyIfPresent = true } } } };
        var keys = Factory().Create(t).Select(c => c.Key).ToList();
        Assert.Equal(new[] { "device:" + P1 + @"\\DMACoalescing" }, keys);
        t.Changes[0].Device.OnlyIfPresent = false;
        Assert.Equal(2, Factory().Create(t).Count);
    }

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

    [Fact] public void Expand_SkipsInstanceWithWrongKind_OthersStillChange()
    {
        Setup();
        var pa = Enum + A + @"\Device Parameters"; var pc = Enum + C + @"\Device Parameters";
        _reg.SetValue(pa, "EnhancedPowerManagementEnabled", "x", RegistryValueKind.String);
        _reg.SetValue(pc, "EnhancedPowerManagementEnabled", 1, RegistryValueKind.DWord);
        var e = Engine(); var t = Tweak();
        Assert.Single(Factory().Create(t));
        Assert.Equal(TweakState.NotApplied, e.Detect(t));
        Assert.True(e.Apply(t));
        Assert.Equal(0, _reg.GetValue(pc, "EnhancedPowerManagementEnabled"));
        Assert.Equal("x", _reg.GetValue(pa, "EnhancedPowerManagementEnabled"));
    }

    [Fact] public void Expand_SkipsUnreadableInstance()
    {
        Setup();
        _reg.Denied.Add(Enum + A);
        Assert.Equal(new[] { C }, Factory().Create(Tweak()).Select(c => c.Key.Substring(7, C.Length)).ToArray());
        _reg.Denied.Add(Enum + "USB");
        Assert.Empty(Factory().Create(Tweak()));
    }

    [Fact] public void Write_Failure_MessageNamesInstanceKey()
    {
        var reg = new LockedRegistry();
        reg.Setup(Enum + A, "HidUsb");
        var c = new ChangeFactory(reg, null, null).Create(Tweak()).Single();
        reg.Lock = true;
        var ex = Assert.Throws<InvalidOperationException>(() => c.Write("0"));
        Assert.Contains(c.Key, ex.Message);
        Assert.IsType<UnauthorizedAccessException>(ex.InnerException);
    }

    [Fact] public void Expand_DeniedDeviceKey_SkipsOnlyThatDevice()
    {
        Setup();
        _reg.Denied.Add(Enum + @"USB\VID_1&PID_1");
        var keys = Factory().Create(Tweak()).Select(c => c.Key).ToList();
        Assert.Single(keys);
        Assert.StartsWith("device:" + C, keys[0]);
    }

    class LockedRegistry : OpTicX.Engine.SystemAccess.IRegistry
    {
        readonly FakeRegistry _f = new FakeRegistry(); public bool Lock;
        public void Setup(string path, string svc) { _f.SetValue(path, "Service", svc, RegistryValueKind.String); }
        public object GetValue(string p, string n) { return _f.GetValue(p, n); }
        public RegistryValueKind? GetValueKind(string p, string n) { return _f.GetValueKind(p, n); }
        public void SetValue(string p, string n, object v, RegistryValueKind k) { if (Lock) throw new UnauthorizedAccessException("locked"); _f.SetValue(p, n, v, k); }
        public System.Collections.Generic.IReadOnlyList<string> GetSubKeyNames(string p) { return _f.GetSubKeyNames(p); }
        public System.Collections.Generic.IReadOnlyList<string> GetValueNames(string p) { return _f.GetValueNames(p); }
        public void DeleteValue(string p, string n) { _f.DeleteValue(p, n); }
        public void DeleteKey(string p) { _f.DeleteKey(p); }
    }
}
