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
        Profiles = new List<string> { "seguro", "competitivo", "extremo" },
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

    [Fact] public void DuplicateId() => Expect("duplicate id", Valid(), Valid());

    [Fact] public void MissingNameEs() => ExpectBroken("missing text", t => t.Name.Es = "");
    [Fact] public void MissingNameEn() => ExpectBroken("missing text", t => t.Name.En = null);
    [Fact] public void MissingDoesEs() => ExpectBroken("missing text", t => t.Does.Es = " ");
    [Fact] public void MissingDoesEn() => ExpectBroken("missing text", t => t.Does.En = null);

    [Fact] public void MissingTradeoffWhenRiskNotLow() => ExpectBroken("missing tradeoff", t => t.Risk = "medium");

    [Fact] public void UnknownProfile() => ExpectBroken("unknown profile", t => t.Profiles.Add("raro"));

    [Fact] public void SeguroWithoutOthersNotCumulative() => ExpectBroken("profiles not cumulative", t => t.Profiles = new List<string> { "seguro" });
    [Fact] public void CompetitivoWithoutExtremoNotCumulative() => ExpectBroken("profiles not cumulative", t => t.Profiles = new List<string> { "competitivo" });

    [Fact]
    public void HighRiskOutsideExtremo() => ExpectBroken("high risk outside extremo", t =>
    {
        t.Risk = "high";
        t.Tradeoff = new LocalizedText { Es = "x", En = "x" };
    });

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
}
