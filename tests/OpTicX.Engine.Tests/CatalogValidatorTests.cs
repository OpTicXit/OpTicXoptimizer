using System;
using System.Collections.Generic;
using System.Linq;
using OpTicX.Engine.Catalog;
using Xunit;

public class CatalogValidatorTests
{
    static TweakDefinition Valid(string id = "t1") => new TweakDefinition
    {
        Id = id, Group = "g", Category = "c", Risk = "low", Type = "toggle",
        Profiles = new List<string> { "seguro", "competitivo", "extremo", "torneo", "hardcore" },
        Name = new LocalizedText { Es = "n", En = "n" },
        Does = new LocalizedText { Es = "d", En = "d" },
        Tradeoff = new LocalizedText(),
        Changes = new List<ChangeSpec> { new ChangeSpec { Registry = new RegistrySpec { Path = @"HKCU\Software\X", Name = "v", Kind = "dword", Applied = "0", Default = "1" } } }
    };

    static IReadOnlyList<string> Run(params TweakDefinition[] t) =>
        CatalogValidator.Validate(new Catalog { Tweaks = t.ToList() });

    static void Expect(string text, params TweakDefinition[] t)
    {
        var errors = Run(t);
        Assert.Contains(errors, e => e.StartsWith(t[0].Id) && e.Contains(text));
    }

    static void ExpectBroken(string text, Action<TweakDefinition> break_)
    {
        var t = Valid(); break_(t); Expect(text, t);
    }

    [Fact] public void ValidCatalog_HasNoErrors() => Assert.Empty(Run(Valid()));

    // A withdrawn option may share its key with the one that replaces it; two live options may not.
    [Fact] public void SharedKey_OnlyWithAWithdrawnOption()
    {
        Assert.Contains(Run(Valid("a"), Valid("b")), e => e.StartsWith("b") && e.Contains("is also used by tweak"));
        var old = Valid("a"); old.Conditions = new System.Collections.Generic.List<string> { "undo-only" }; old.Profiles = new System.Collections.Generic.List<string>();
        Assert.Empty(Run(old, Valid("b")));
        Assert.Empty(Run(Valid("b"), old));
        Assert.Contains(Run(old, Valid("b"), Valid("c")), e => e.StartsWith("c") && e.Contains("is also used by tweak"));
    }

    [Fact] public void DuplicateId() => Expect("duplicate id", Valid(), Valid());

    // A change whose applied value is the default never shows as applied on a stock PC: the row stays Partial.
    [Fact] public void AppliedEqualsDefault() => ExpectBroken("applied equals default", t => t.Changes[0].Registry.Default = "0");

    [Fact] public void MissingNameEs() => ExpectBroken("missing text", t => t.Name.Es = "");
    [Fact] public void MissingNameEn() => ExpectBroken("missing text", t => t.Name.En = null);
    [Fact] public void MissingDoesEs() => ExpectBroken("missing text", t => t.Does.Es = " ");
    [Fact] public void MissingDoesEn() => ExpectBroken("missing text", t => t.Does.En = null);

    [Fact] public void MissingTradeoffWhenRiskNotLow() => ExpectBroken("missing tradeoff", t => t.Risk = "medium");

    // App-only switches (Wi-Fi, Bluetooth) belong to no profile.
    [Fact] public void EmptyProfilesAccepted()
    {
        var t = Valid(); t.Profiles = new List<string>();
        Assert.Empty(Run(t));
    }

    [Fact] public void UnknownProfile() => ExpectBroken("unknown profile", t => t.Profiles.Add("raro"));

    [Fact] public void SeguroWithoutOthersNotCumulative() => ExpectBroken("profiles not cumulative", t => t.Profiles = new List<string> { "seguro" });
    [Fact] public void CompetitivoWithoutExtremoNotCumulative() => ExpectBroken("profiles not cumulative", t => t.Profiles = new List<string> { "competitivo" });

    [Fact] public void ExtremoWithoutTorneoNotCumulative() => ExpectBroken("profiles not cumulative", t => t.Profiles = new List<string> { "extremo" });
    [Fact] public void TorneoWithoutHardcoreNotCumulative() => ExpectBroken("profiles not cumulative", t => t.Profiles = new List<string> { "torneo" });

    static void HighRisk(TweakDefinition t, params string[] profiles)
    {
        t.Risk = "high";
        t.Tradeoff = new LocalizedText { Es = "x", En = "x" };
        t.Profiles = new List<string>(profiles);
    }
    [Fact] public void HardcoreOnly_HighRisk_Ok() { var t = Valid(); HighRisk(t, "hardcore"); Assert.Empty(Run(t)); }
    [Fact] public void TorneoAndHardcore_HighRisk_Ok() { var t = Valid(); HighRisk(t, "torneo", "hardcore"); Assert.Empty(Run(t)); }

    [Fact]
    public void HighRiskOutsideExtremo() => ExpectBroken("high risk outside extremo", t =>
    {
        t.Risk = "high";
        t.Tradeoff = new LocalizedText { Es = "x", En = "x" };
    });

    static void WithChange(TweakDefinition t, ChangeSpec c) { t.Changes = new List<ChangeSpec> { c }; }

    [Fact]
    public void Validator_AppxAndExclusionSpecs()
    {
        var ok = Valid(); WithChange(ok, new ChangeSpec { Appx = new AppxSpec { Package = "Microsoft.XboxApp", Applied = "absent", Default = "present" } });
        Assert.Empty(Run(ok));
        var ok2 = Valid("t2"); WithChange(ok2, new ChangeSpec { DefenderExclusion = new DefenderExclusionSpec { Path = @"C:\Games", Applied = "present", Default = "absent" } });
        Assert.Empty(Run(ok2));
        ExpectBroken("appx value", t => WithChange(t, new ChangeSpec { Appx = new AppxSpec { Package = "X.Y", Applied = "removed", Default = "present" } }));
        ExpectBroken("bad appx package", t => WithChange(t, new ChangeSpec { Appx = new AppxSpec { Package = "a';rm x", Applied = "absent", Default = "present" } }));
        ExpectBroken("defender-exclusion value", t => WithChange(t, new ChangeSpec { DefenderExclusion = new DefenderExclusionSpec { Path = @"C:\Games", Applied = "yes", Default = "absent" } }));
        ExpectBroken("bad defender exclusion path", t => WithChange(t, new ChangeSpec { DefenderExclusion = new DefenderExclusionSpec { Path = @"C:\a'b", Applied = "present", Default = "absent" } }));
    }

    [Fact] public void ToggleWithoutChanges() => ExpectBroken("no changes", t => t.Changes = new List<ChangeSpec>());

    [Fact] public void ChangeWithZeroTypes() => ExpectBroken("exactly one change type", t => t.Changes = new List<ChangeSpec> { new ChangeSpec() });

    [Fact]
    public void ChangeWithTwoTypes() => ExpectBroken("exactly one change type", t =>
        t.Changes[0].Service = new ServiceSpec { Name = "s", Applied = "disabled", Default = "manual" });

    [Fact] public void MissingApplied() => ExpectBroken("missing applied/default", t => t.Changes[0].Registry.Applied = null);
    [Fact] public void MissingDefault() => ExpectBroken("missing applied/default", t => t.Changes[0].Registry.Default = "");

    [Fact] public void BadRegistryHive() => ExpectBroken("bad registry hive", t => t.Changes[0].Registry.Path = @"HKCR\X");
    [Fact] public void BadRegistryKind() => ExpectBroken("bad registry kind", t => t.Changes[0].Registry.Kind = "binary");

    [Fact] public void MissingGroup() => ExpectBroken("missing group", t => t.Group = "");

    static ChangeSpec Svc(string name = "Spooler", string applied = "disabled", string def = "auto") =>
        new ChangeSpec { Service = new ServiceSpec { Name = name, Applied = applied, Default = def } };
    static ChangeSpec Bcd(string element = "disabledynamictick", string applied = "yes", string def = "<absent>") =>
        new ChangeSpec { Bcd = new BcdSpec { Element = element, Applied = applied, Default = def } };
    static ChangeSpec Scheme(string applied = "high-performance", string def = "balanced") =>
        new ChangeSpec { PowerScheme = new PowerSchemeSpec { Applied = applied, Default = def } };
    static ChangeSpec Setting(string mode = "ac", string applied = "100", string def = "5", string sub = "54533251-82be-4824-96c1-47b60b740d00", string set = "893dee8e-2bef-41e0-89c6-b55d0929964c", string scheme = "opticx") =>
        new ChangeSpec { PowerSetting = new PowerSettingSpec { Subgroup = sub, Setting = set, Mode = mode, Scheme = scheme, Applied = applied, Default = def } };
    static Action<TweakDefinition> With(ChangeSpec c) => t => t.Changes = new List<ChangeSpec> { c };
    static void ExpectOk(Action<TweakDefinition> change) { var t = Valid(); change(t); Assert.Empty(Run(t)); }

    [Theory]
    [InlineData("dword", "4294967295")] [InlineData("dword", "<absent>")] [InlineData("qword", "18446744073709551615")] [InlineData("string", " any text ")]
    public void RegistryValue_Accepted(string kind, string v)
    {
        ExpectOk(t => { var r = t.Changes[0].Registry; r.Kind = kind; r.Applied = v; r.Default = "0"; });
        ExpectOk(t => { var r = t.Changes[0].Registry; r.Kind = kind; r.Applied = "0"; r.Default = v; });
    }

    [Theory]
    [InlineData("dword", "0x10")] [InlineData("dword", "010")] [InlineData("dword", "+1")] [InlineData("dword", " 1")] [InlineData("dword", "-1")]
    [InlineData("dword", "4294967296")] [InlineData("dword", "abc")] [InlineData("qword", "18446744073709551616")] [InlineData("qword", "1.0")]
    public void RegistryValue_NotCanonicalDecimal(string kind, string v)
    {
        ExpectBroken("canonical decimal", t => { t.Changes[0].Registry.Kind = kind; t.Changes[0].Registry.Applied = v; });
        ExpectBroken("canonical decimal", t => { t.Changes[0].Registry.Kind = kind; t.Changes[0].Registry.Default = v; });
    }

    [Fact] public void RegistryNameRequired() => ExpectBroken("missing registry name", t => t.Changes[0].Registry.Name = "");

    [Fact] public void ServiceValid() => ExpectOk(With(Svc()));
    [Theory] [InlineData("disabled", "Auto")] [InlineData("off", "auto")] [InlineData("demand", "manual")]
    public void ServiceBadState(string applied, string def) => ExpectBroken("bad service start type", With(Svc(applied: applied, def: def)));
    [Theory] [InlineData("Spool er")] [InlineData("a\"b")] [InlineData("a&b")] [InlineData("")]
    public void ServiceBadName(string name) => ExpectBroken("bad token", With(Svc(name)));

    [Fact] public void TaskValid() => ExpectOk(With(new ChangeSpec { Task = new TaskSpec { Path = @"\Microsoft\X", Applied = "disabled", Default = "enabled" } }));
    [Fact] public void TaskBadState() => ExpectBroken("bad task state", With(new ChangeSpec { Task = new TaskSpec { Path = @"\X", Applied = "off", Default = "enabled" } }));

    [Fact] public void BcdValid() => ExpectOk(With(Bcd()));
    [Theory] [InlineData("Yes")] [InlineData(" yes")] [InlineData("yes ")]
    public void BcdBadValue(string v) => ExpectBroken("bad bcd value", With(Bcd(applied: v)));
    [Theory] [InlineData("disable dynamictick")] [InlineData("x;y")]
    public void BcdBadElement(string e) => ExpectBroken("bad token", With(Bcd(e)));

    [Theory] [InlineData("high-performance")] [InlineData("power-saver")] [InlineData("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c")]
    public void SchemeValid(string v) => ExpectOk(With(Scheme(v)));
    [Theory] [InlineData("turbo")] [InlineData("<absent>")] [InlineData("8c5e7fda-e8bf-4a96-9a85")] [InlineData("{8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c}")]
    public void SchemeBad(string v) => ExpectBroken("bad power scheme", With(Scheme(v)));

    [Fact] public void SettingValid() => ExpectOk(With(Setting()));
    [Theory] [InlineData("AC")] [InlineData("both")] [InlineData(null)]
    public void SettingBadMode(string mode) => ExpectBroken("bad power mode", With(Setting(mode)));
    [Theory] [InlineData("0x64")] [InlineData("<absent>")] [InlineData("05")]
    public void SettingBadValue(string v) => ExpectBroken("canonical decimal", With(Setting(applied: v)));
    [Fact] public void SettingBadSubgroup() => ExpectBroken("lowercase GUID", With(Setting(sub: "SUB PROCESSOR")));
    [Fact] public void SettingBadSetting() => ExpectBroken("lowercase GUID", With(Setting(set: "A|B")));
    // Backup keys are case-sensitive and the power screen uses lowercase GUIDs: aliases or uppercase would save a second original.
    [Theory]
    [InlineData("SUB_PROCESSOR", "893dee8e-2bef-41e0-89c6-b55d0929964c")]
    [InlineData("54533251-82be-4824-96c1-47b60b740d00", "PROCTHROTTLEMIN")]
    [InlineData("54533251-82BE-4824-96C1-47B60B740D00", "893dee8e-2bef-41e0-89c6-b55d0929964c")]
    [InlineData("54533251-82be-4824-96c1-47b60b740d00", "893DEE8E-2BEF-41E0-89C6-B55D0929964C")]
    public void PowerSetting_AliasOrUppercase_Rejected(string sub, string set) => ExpectBroken("lowercase GUID", With(Setting(sub: sub, set: set)));

    [Fact] public void UnknownRisk() => ExpectBroken("unknown risk", t => { t.Risk = "extreme"; t.Tradeoff = new LocalizedText { Es = "x", En = "x" }; });
    [Fact] public void UnknownType() => ExpectBroken("unknown type", t => t.Type = "button");
    [Fact] public void UnknownCondition() => ExpectBroken("unknown condition 'desktop'", t => t.Conditions = new List<string> { "laptop-warn", "desktop" });
    [Fact] public void KnownConditions() => ExpectOk(t => t.Conditions = new List<string> { "desktop-only", "laptop-warn", "nvidia", "amd", "intel" });

    [Fact] public void DuplicateChangeKey_AcrossTweaks()
    {
        var a = Valid("a"); var b = Valid("b");
        b.Changes[0].Registry.Path = @"HKCU\software\x"; // same value, different case
        Assert.Contains(Run(a, b), e => e.StartsWith("b:") && e.Contains("change key") && e.Contains("'a'"));
    }

    [Fact] public void DuplicateChangeKey_PowerSetting()
    {
        var a = Valid("a"); With(Setting())(a);
        var b = Valid("b"); With(Setting(applied: "50"))(b);
        Assert.Contains(Run(a, b), e => e.StartsWith("b:") && e.Contains("change key"));
    }

    [Fact] public void DistinctKeys_NoError()
    {
        var a = Valid("a"); var b = Valid("b"); b.Changes[0].Registry.Name = "other";
        var c = Valid("c"); With(Setting("ac"))(c);
        var d = Valid("d"); With(Setting(set: "bc5038f7-23e0-4960-96da-33abaf5935ec"))(d);
        Assert.Empty(Run(a, b, c, d));
    }

    [Fact] public void Validator_SchemeAndSettingsTogetherNowOk()
    {
        var a = Valid("a"); With(Scheme("opticx"))(a);
        var b = Valid("b"); With(Setting())(b);
        Assert.Empty(Run(a, b));
    }

    [Fact] public void Validator_PowerSettingNeedsOpticxAc()
    {
        ExpectBroken("opticx", With(Setting(scheme: null)));
        ExpectBroken("opticx", With(Setting(mode: "dc")));
    }

    static ChangeSpec PowAttr(string applied = "visible", string def = null) => new ChangeSpec { PowerAttributes = new PowerAttributesSpec { Applied = applied } };

    [Fact] public void PowerAttributes_Visible_HasNoErrors()
    {
        var t = Valid(); t.Changes = new List<ChangeSpec> { PowAttr() };
        Assert.Empty(Run(t));
    }

    [Fact] public void PowerAttributes_AppliedMustBeVisible() => ExpectBroken("power-attributes", t => t.Changes = new List<ChangeSpec> { PowAttr("hidden") });

    static ChangeSpec Dev(string kind = "dword", string applied = "0", string def = "1", string name = "n") => new ChangeSpec { Device = new DeviceSpec {
        Enumerator = "USB", Services = new List<string> { "hidusb" }, Subkey = "Device Parameters", Name = name, Kind = kind, Applied = applied, Default = def } };

    [Fact] public void Device_Valid_HasNoErrors()
    {
        var t = Valid(); t.Changes = new List<ChangeSpec> { Dev(), Dev("binary", "04", "<absent>", "m") };
        Assert.Empty(Run(t));
    }

    [Fact] public void Validator_DeviceNeedsServicesOrClass()
    {
        ExpectBroken("device", t => { var d = Dev(); d.Device.Services = null; t.Changes = new List<ChangeSpec> { d }; });
        var ok = Valid(); var c = Dev(); c.Device.Services = null; c.Device.ClassGuid = "{4d36e972-e325-11ce-bfc1-08002be10318}"; c.Device.Target = "driver"; c.Device.Subkey = null;
        ok.Changes = new List<ChangeSpec> { c };
        Assert.Empty(Run(ok));
    }

    [Fact] public void Device_BadKind() => ExpectBroken("device", t => t.Changes = new List<ChangeSpec> { Dev("qword") });

    [Fact] public void Device_BadBinaryValue()
    {
        foreach (var bad in new[] { "4", "0G", "0A" })
            ExpectBroken("device value", t => t.Changes = new List<ChangeSpec> { Dev("binary", bad, "00") });
    }

    [Fact] public void Device_BadToken_EmptyNames()
    {
        ExpectBroken("device", t => { var d = Dev(); d.Device.Enumerator = "U SB"; t.Changes = new List<ChangeSpec> { d }; });
        ExpectBroken("device", t => { var d = Dev(); d.Device.Services = new List<string> { "a;b" }; t.Changes = new List<ChangeSpec> { d }; });
        ExpectBroken("device", t => { var d = Dev(); d.Device.Subkey = ""; t.Changes = new List<ChangeSpec> { d }; });
        ExpectBroken("device", t => { var d = Dev(); d.Device.Name = " "; t.Changes = new List<ChangeSpec> { d }; });
    }

    [Fact] public void Device_DuplicateAcrossTweaks()
    {
        var a = Valid("a"); a.Changes = new List<ChangeSpec> { Dev() };
        var b = Valid("b"); b.Changes = new List<ChangeSpec> { Dev() };
        Assert.Contains(Run(a, b), e => e.StartsWith("b") && e.Contains("also used by tweak 'a'"));
    }

    [Fact] public void Device_PlusRegistry_NotExactlyOneType()
    {
        var c = Dev(); c.Registry = Valid().Changes[0].Registry;
        ExpectBroken("exactly one change type", t => t.Changes = new List<ChangeSpec> { c });
    }

    [Fact] public void UndoOnly_cannot_sit_in_a_profile()
    {
        ExpectBroken("undo-only option cannot be in a profile", t => t.Conditions = new List<string> { "undo-only" });
        var ok = Valid(); ok.Profiles = new List<string>(); ok.Conditions = new List<string> { "undo-only" };
        Assert.Empty(Run(ok));
    }
}
