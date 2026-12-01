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

public class PowerAttributeChangeTests : IDisposable
{
    const string Root = @"HKLM\SYSTEM\CurrentControlSet\Control\Power\PowerSettings\";
    const string S1 = "aaaa", S2 = "bbbb", G = "sub1";
    readonly string _dir = Path.Combine(Path.GetTempPath(), "opticx-pa-" + Guid.NewGuid().ToString("N"));
    readonly FakeRegistry _reg = new FakeRegistry();

    public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

    void Attr(string setting, int v) => _reg.SetValue(Root + G + "\\" + setting, "Attributes", v, RegistryValueKind.DWord);
    object Get(string setting) => _reg.GetValue(Root + G + "\\" + setting, "Attributes");

    static readonly TweakDefinition Tweak = new TweakDefinition
    {
        Id = "pa", Type = "toggle",
        Changes = new List<ChangeSpec> { new ChangeSpec { PowerAttributes = new PowerAttributesSpec { Applied = "visible" } } }
    };

    ChangeFactory Factory() => new ChangeFactory(_reg, null, null);
    TweakEngine Engine() => new TweakEngine(new BackupStore(Path.Combine(_dir, "m.json"), Path.Combine(_dir, "u.json")),
        t => Factory().Create(t), t => true, s => { }, () => false);

    [Fact] public void Expand_OneChangePerSettingAtDepthTwo()
    {
        Attr(S1, 1); Attr(S2, 0);
        _reg.Keys.Add(Root + G + "\\" + S1 + @"\PossibleValues");
        _reg.Keys.Add(Root + G + "\\" + S1 + @"\DefaultPowerSchemeValues");
        var cs = Factory().Create(Tweak);
        Assert.Equal(new[] { "power-attr:sub1:aaaa", "power-attr:sub1:bbbb" }, cs.Select(c => c.Key).ToArray());
        Assert.All(cs, c => { Assert.Equal(Scope.Machine, c.Scope); Assert.Equal("0", c.AppliedValue); Assert.Equal(Values.Absent, c.DefaultValue); });
    }

    [Fact] public void Hidden_ReadsOne_ShowClearsOnlyBitOne_RevertRestoresExactValue()
    {
        Attr(S1, 3);
        var e = Engine(); var c = Factory().Create(Tweak).Single();
        Assert.Equal("1", c.ReadCurrent());
        e.SetValue(c, "0", "t");
        Assert.Equal(2, Get(S1));
        Assert.True(e.RevertValue(c, "t"));
        Assert.Equal(3, Get(S1));
    }

    [Fact] public void MissingAttributes_ReadsZero_WriteOneCreatesIt()
    {
        _reg.Keys.Add(Root + G + "\\" + S1);
        var c = Factory().Create(Tweak).Single();
        Assert.Equal("0", c.ReadCurrent());
        c.Write("1");
        Assert.Equal(1, Get(S1));
    }

    [Fact] public void Expand_SkipsSettingWithNonDwordAttributes_OthersIncluded()
    {
        Attr(S1, 1);
        _reg.SetValue(Root + G + "\\" + S2, "Attributes", "x", RegistryValueKind.String);
        Assert.Equal(new[] { "power-attr:sub1:aaaa" }, Factory().Create(Tweak).Select(c => c.Key).ToArray());
    }

    [Fact] public void Expand_SkipsDeniedSetting()
    {
        Attr(S1, 1); Attr(S2, 1);
        _reg.Denied.Add(Root + G + "\\" + S2);
        Assert.Equal(new[] { "power-attr:sub1:aaaa" }, Factory().Create(Tweak).Select(c => c.Key).ToArray());
    }

    [Fact] public void Write_NonDwordExisting_ThrowsNamingKey_DoesNotOverwrite()
    {
        _reg.SetValue(Root + G + "\\" + S1, "Attributes", "x", RegistryValueKind.String);
        var c = new PowerAttributeChange(G, S1, _reg);
        var ex = Assert.Throws<InvalidOperationException>(() => c.Write("0"));
        Assert.Contains("power-attr:sub1:aaaa", ex.Message);
        Assert.Equal("x", Get(S1));
    }

    [Fact] public void AbsentDefault_WriteIsNoOp()
    {
        Attr(S1, 1);
        var c = Factory().Create(Tweak).Single();
        Engine().ResetValue(c, c.DefaultValue, "t");
        Assert.Equal(1, Get(S1));
    }

    [Fact] public void Tweak_AllVisible_Applied_OneHidden_Partial()
    {
        Attr(S1, 0); Attr(S2, 0);
        var e = Engine();
        Assert.Equal(TweakState.Applied, e.Detect(Tweak));
        Attr(S2, 1);
        Assert.Equal(TweakState.Partial, e.Detect(Tweak));
        e.Apply(Tweak);
        Assert.Equal(0, Get(S2));
    }
}
