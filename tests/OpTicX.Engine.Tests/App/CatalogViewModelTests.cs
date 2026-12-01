using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using OpTicX.App.Infrastructure;
using OpTicX.App.ViewModels;
using OpTicX.Engine.Backup;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Engine;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

public class CatalogViewModelTests : IDisposable
{
    class ThrowingChange : FakeChange
    {
        public ThrowingChange(string k) : base(k, "7", "0", "1") { }
        public override void Write(string value) => throw new InvalidOperationException("boom");
    }

    readonly string dir = Path.Combine(Path.GetTempPath(), "opticx-cvm-" + Guid.NewGuid().ToString("N"));
    readonly List<string> log = new List<string>();
    readonly Dictionary<string, FakeChange> fakes = new Dictionary<string, FakeChange>();
    readonly Dictionary<string, bool> compatible = new Dictionary<string, bool>();
    readonly BackupStore backup;
    readonly Localizer loc;
    readonly OperationRunner runner = new OperationRunner(a => { a(); return Task.CompletedTask; });

    public CatalogViewModelTests()
    {
        backup = new BackupStore(Path.Combine(dir, "m.json"), Path.Combine(dir, "u.json"));
        loc = new Localizer(Path.Combine(dir, "language.txt"), new CultureInfo("en-US"));
    }

    public void Dispose() { if (Directory.Exists(dir)) Directory.Delete(dir, true); }

    TweakDefinition Def(string id, string es, string en, string risk = "low", string type = "toggle", string profile = "seguro", string cat = "c", FakeChange change = null)
    {
        fakes[id] = change ?? new FakeChange("k-" + id, "7", "0", "1");
        return new TweakDefinition
        {
            Id = id, Category = cat, Risk = risk, Type = type, Profiles = new List<string> { profile },
            Name = new LocalizedText { Es = es, En = en }, Does = new LocalizedText { Es = "hace " + es, En = "does " + en },
            Tradeoff = new LocalizedText { Es = "t", En = "t" },
        };
    }

    CliContext Ctx(params TweakDefinition[] defs) => new CliContext
    {
        Catalog = new Catalog { Tweaks = defs.ToList() },
        Engine = new TweakEngine(backup, t => new IChange[] { fakes[t.Id] }, t => !compatible.TryGetValue(t.Id, out var ok) || ok, log.Add, () => false),
        Log = log.Add,
    };

    TweakRowViewModel Row(TweakDefinition d) => new TweakRowViewModel(d, Ctx(d), loc, runner);
    CatalogViewModel Cat(params TweakDefinition[] defs) => new CatalogViewModel(Ctx(defs), loc, runner);
    static List<string> Ids(CatalogViewModel c) => c.View.Cast<TweakRowViewModel>().Select(r => r.Tweak.Id).ToList();

    [Fact] public void Row_Untouched_NotApplied() => Assert.Equal(RowStatus.NotApplied, Row(Def("a", "A", "A")).Status);

    [Fact]
    public async Task Row_AfterToggle_Applied()
    {
        var r = Row(Def("a", "A", "A"));
        await r.ToggleAsync();
        Assert.Equal(RowStatus.Applied, r.Status);
        Assert.True(r.IsOn);
    }

    [Fact]
    public async Task Row_ToggleTwice_RevertsToOriginal()
    {
        var r = Row(Def("a", "A", "A"));
        await r.ToggleAsync(); await r.ToggleAsync();
        Assert.Equal("7", fakes["a"].Value);
        Assert.Equal(RowStatus.NotApplied, r.Status);
    }

    [Fact]
    public async Task Row_WindowsReverted_ShowsRevertedByWindows()
    {
        var r = Row(Def("a", "A", "A"));
        await r.ToggleAsync();
        fakes["a"].Value = "7";
        r.Refresh();
        Assert.Equal(RowStatus.RevertedByWindows, r.Status);
    }

    [Fact]
    public async Task Row_Incompatible_NotCompatibleAndToggleDoesNothing()
    {
        var d = Def("a", "A", "A");
        compatible["a"] = false;
        var r = Row(d);
        Assert.Equal(RowStatus.NotCompatible, r.Status);
        Assert.False(r.Toggle.CanExecute(null));
        await r.ToggleAsync();
        Assert.Equal(0, fakes["a"].Writes);
    }

    [Fact]
    public async Task Row_ApplyThrows_StatusErrorWithMessage_OtherRowsUnaffected()
    {
        var bad = Row(Def("a", "A", "A", change: new ThrowingChange("k-a")));
        var other = Row(Def("b", "B", "B"));
        await bad.ToggleAsync();
        Assert.Equal(RowStatus.Error, bad.Status);
        Assert.Contains("boom", bad.ErrorMessage);
        Assert.Contains(log, l => l.Contains("boom"));
        Assert.Equal(RowStatus.NotApplied, other.Status);
        await other.ToggleAsync();
        Assert.Equal(RowStatus.Applied, other.Status);
    }

    [Fact]
    public async Task Row_RestoreDefaults_WritesDefault()
    {
        var r = Row(Def("a", "A", "A"));
        await r.ToggleAsync();
        await r.RestoreDefaultsAsync();
        Assert.Equal("1", fakes["a"].Value);
    }

    [Fact]
    public void Row_LanguageChange_UpdatesTexts()
    {
        loc.Language = "en";
        var r = Row(Def("a", "Nombre", "Name"));
        var changed = new List<string>();
        r.PropertyChanged += (s, e) => changed.Add(e.PropertyName);
        Assert.Equal("Name", r.Name);
        loc.Language = "es";
        Assert.Equal("Nombre", r.Name);
        Assert.Equal("hace Nombre", r.Does);
        Assert.Contains("Name", changed);
    }

    [Fact] public void Row_ActionType_HasNoSwitch() => Assert.True(Row(Def("a", "A", "A", type: "action")).IsAction);

    [Fact]
    public void Catalog_Search_FiltersCaseInsensitive()
    {
        loc.Language = "en";
        var c = Cat(Def("a", "A", "Game Mode"), Def("b", "B", "Network"));
        c.Search = "gAmE";
        Assert.Equal(new[] { "a" }, Ids(c));
        c.Search = "does net";
        Assert.Equal(new[] { "b" }, Ids(c));
    }

    [Fact]
    public async Task Catalog_FilterApplied_OnlyApplied()
    {
        var c = Cat(Def("a", "A", "A"), Def("b", "B", "B"));
        await c.Rows.First(r => r.Tweak.Id == "b").ToggleAsync();
        c.Filter = CatalogFilter.Applied;
        Assert.Equal(new[] { "b" }, Ids(c));
    }

    [Fact]
    public void Catalog_FilterHighRisk()
    {
        var c = Cat(Def("a", "A", "A", "low"), Def("b", "B", "B", "high"));
        c.Filter = CatalogFilter.HighRisk;
        Assert.Equal(new[] { "b" }, Ids(c));
    }

    [Fact]
    public void Catalog_FilterProfile_OnlyMembers()
    {
        var c = Cat(Def("a", "A", "A", profile: "seguro"), Def("b", "B", "B", profile: "hardcore"));
        c.ProfileFilter = "hardcore";
        Assert.Equal(new[] { "b" }, Ids(c));
        c.ProfileFilter = null;
        Assert.Equal(2, Ids(c).Count);
    }

    [Fact]
    public void Catalog_ProfileOptions_FromKnownProfilesPlusAll()
    {
        var c = Cat(Def("a", "A", "A"));
        Assert.Equal(new string[] { null }.Concat(CatalogValidator.KnownProfiles).ToList(), c.ProfileOptions.Select(o => o.Id).ToList());
        c.SelectedProfile = c.ProfileOptions.First(o => o.Id == "torneo");
        Assert.Equal("torneo", c.ProfileFilter);
        c.ProfileFilter = "hardcore";
        Assert.Equal("hardcore", c.SelectedProfile.Id);
        c.ProfileFilter = null;
        Assert.Null(c.SelectedProfile.Id);
    }
}
