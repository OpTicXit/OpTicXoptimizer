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

    class FlakyChange : FakeChange
    {
        public bool Fail;
        public FlakyChange(string k) : base(k, "7", "0", "1") { }
        public override void Write(string value) { if (Fail) throw new InvalidOperationException("boom"); base.Write(value); }
    }

    TweakRowViewModel Row(TweakDefinition d, OperationRunner r = null) => new TweakRowViewModel(d, Ctx(d), loc, r ?? runner);
    CatalogViewModel Cat(params TweakDefinition[] defs) => new CatalogViewModel(Ctx(defs), loc, runner);
    static List<string> Ids(CatalogViewModel c) => c.View.Cast<TweakRowViewModel>().Select(r => r.Tweak.Id).ToList();

    TweakRowViewModel ConfirmRow(TweakDefinition d, List<string> asked, bool answer)
    {
        loc.Resource = k => k == "Catalog.HighRiskConfirm" ? "{0}|{1}" : k;
        return new TweakRowViewModel(d, Ctx(d), loc, runner, m => { asked.Add(m); return answer; });
    }

    [Fact]
    public async Task HighRiskToggle_AsksAndCancelKeepsOff()
    {
        var asked = new List<string>();
        var r = ConfirmRow(Def("a", "A", "A", risk: "high"), asked, false);
        var raised = new List<string>();
        r.PropertyChanged += (s, e) => raised.Add(e.PropertyName);
        await r.ToggleAsync();
        Assert.Equal(new[] { "A|t" }, asked);
        Assert.Equal(0, fakes["a"].Writes);
        Assert.False(r.IsOn);
        Assert.Contains(nameof(TweakRowViewModel.IsOn), raised);
    }

    [Fact]
    public async Task HighRiskToggle_ConfirmApplies()
    {
        var asked = new List<string>();
        var r = ConfirmRow(Def("a", "A", "A", risk: "high"), asked, true);
        await r.ToggleAsync();
        Assert.Single(asked);
        Assert.True(r.IsOn);
    }

    [Fact]
    public async Task LowRiskToggle_NoPrompt()
    {
        var asked = new List<string>();
        var r = ConfirmRow(Def("a", "A", "A"), asked, false);
        await r.ToggleAsync();
        Assert.Empty(asked);
        Assert.True(r.IsOn);
    }

    [Fact]
    public async Task RevertHighRisk_NoPrompt()
    {
        var asked = new List<string>();
        var d = Def("a", "A", "A", risk: "high");
        var r = ConfirmRow(d, asked, true);
        await r.ToggleAsync();
        asked.Clear();
        await r.ToggleAsync();
        Assert.Empty(asked);
        Assert.False(r.IsOn);
    }

    [Fact]
    public void TamperSkipped_ShowsSkippedLabel()
    {
        loc.Resource = k => k;
        var d = Def("a", "A", "A");
        d.Conditions = new List<string> { "tamper-off" };
        compatible["a"] = false;
        Assert.Equal("Catalog.SkippedTamper", Row(d).NotCompatibleText);
        var o = Def("b", "B", "B");
        compatible["b"] = false;
        Assert.Equal("Status.NotCompatible", Row(o).NotCompatibleText);
    }

    // It used to say "Windows build 19045-" on almost every row, whatever the cause.
    [Fact]
    public async Task One_button_takes_every_piece_of_Copilot_off_and_brings_it_back()
    {
        loc.Resource = k => k;
        var ids = CatalogSliceViewModel.Copilot; var ctx = Ctx(ids.Concat(new[] { "appx-maps" }).Select(i => Def(i, i, i)).ToArray());
        fakes["windows-ai-off"].Value = "0"; compatible["notepad-paint-ai-off"] = false; // one already on, one this Windows does not have
        var asked = new List<string>(); var yes = false;
        var rows = ctx.Catalog.Tweaks.Select(t => new TweakRowViewModel(t, ctx, loc, runner)).ToList(); rows.ForEach(r => r.Refresh());
        var vm = new CatalogSliceViewModel(Page.Debloat, rows, ctx, loc, runner, t => { asked.Add(t); return yes; });
        await vm.CopilotAsync(true); Assert.Single(asked); Assert.Equal("7", fakes["appx-copilot"].Value); // said no
        yes = true; await vm.CopilotAsync(true);
        Assert.All(ids.Where(i => i != "notepad-paint-ai-off"), i => Assert.Equal("0", fakes[i].Value));
        Assert.Equal("7", fakes["appx-maps"].Value); Assert.False(vm.CopilotLeft); Assert.True(vm.CopilotUndo);
        await vm.CopilotAsync(false); Assert.Equal("7", fakes["appx-copilot"].Value); Assert.True(vm.CopilotLeft); Assert.False(vm.CopilotUndo);
    }

    [Fact]
    public void NotCompatible_SaysTheRealCause()
    {
        loc.Resource = k => k;
        var d = Def("a", "A", "A");
        d.Conditions = new List<string> { "laptop-warn", "nvidia" };
        d.Windows = new BuildRange { Min = 19045 };
        compatible["a"] = false;
        var ctx = Ctx(d);
        ctx.System = new OpTicX.Engine.SystemAccess.SystemInfo(22631, false, new List<string> { "amd" });
        Assert.Equal("Why.nvidia", new TweakRowViewModel(d, ctx, loc, runner).ReasonLine);
        ctx.System = new OpTicX.Engine.SystemAccess.SystemInfo(22631, false, new List<string> { "nvidia" });
        Assert.Equal("Why.missing", new TweakRowViewModel(d, ctx, loc, runner).ReasonLine);
    }

    [Theory, InlineData(4000, "agosto de 2026|26100.4000", true), InlineData(9168, "Why.feature", false), InlineData(0, "Why.feature", false)]
    public void FeatureNotHere_NamesTheUpdateThatBringsIt(int revision, string text, bool button)
    {
        loc.Resource = k => k == "Why.update" ? "{0}|{1}" : k; loc.Language = "es";
        var d = Def("a", "A", "A"); d.Changes = new List<ChangeSpec> { new ChangeSpec { Feature = new FeatureSpec { Id = 1, Update = "2026-08", Revision = 9168 } } };
        compatible["a"] = false;
        var ctx = Ctx(d); ctx.System = new OpTicX.Engine.SystemAccess.SystemInfo(26100, false, new List<string>()) { Revision = revision };
        var row = new TweakRowViewModel(d, ctx, loc, runner);
        Assert.Equal(text, row.ReasonLine); Assert.Equal(button, row.NeedsUpdate);
    }

    [Theory, InlineData(26300, 10251, "Featured.Included", false), InlineData(26100, 4000, "octubre de 2026|26100.4000", true), InlineData(26100, 0, "", false)]
    public void InfoOfAnUpdate_SaysWhetherThisWindowsHasIt(int build, int revision, string text, bool button)
    {
        loc.Resource = k => k == "Why.update" ? "{0}|{1}" : k; loc.Language = "es";
        var d = Def("a", "A", "A"); d.Type = "info"; d.Changes = null; d.Update = new UpdateSpec { Month = "2026-10", Build = 26100, Revision = 9711 };
        var ctx = Ctx(d); ctx.System = new OpTicX.Engine.SystemAccess.SystemInfo(build, false, new List<string>()) { Revision = revision };
        var row = new TweakRowViewModel(d, ctx, loc, runner);
        Assert.Equal(text, row.ReasonLine); Assert.Equal(button, row.NeedsUpdate);
    }

    [Theory, InlineData(22631, 4000, false), InlineData(22631, 4112, true), InlineData(26100, 863, true), InlineData(22000, 9000, false)]
    public void HasUpdate_ComparesWithinTheSameFamily(int build, int revision, bool has) =>
        Assert.Equal(has, new OpTicX.Engine.SystemAccess.SystemInfo(build, false, new List<string>()) { Revision = revision }.HasUpdate(22621, 4112));

    // "Se omite" already says why; the reason line must not show the Windows build range.
    [Fact]
    public void TamperSkipped_ReasonLineIsVisibleText_OtherRowsHaveNone()
    {
        loc.Resource = k => k;
        var d = Def("a", "A", "A");
        d.Conditions = new List<string> { "tamper-off" };
        compatible["a"] = false;
        Assert.Equal("Catalog.SkippedTamper", Row(d).ReasonLine);
        Assert.Equal("", Row(Def("b", "B", "B")).ReasonLine);
    }

    [Fact]
    public void TamperSkipped_ReasonHasNoBuildText()
    {
        var d = Def("a", "A", "A");
        d.Conditions = new List<string> { "tamper-off" };
        d.Windows = new BuildRange { Min = 19045 };
        compatible["a"] = false;
        Assert.DoesNotContain("build", Row(d).IncompatibleReason ?? "");
    }

    // Startup: the states are read off the window's thread, and building the catalog must not read them a second time.
    [Fact]
    public async Task ReadAll_GivesTheFirstView_WithoutReadingAgain()
    {
        var on = Def("a", "A", "A"); var off = Def("b", "B", "B"); var not = Def("c", "C", "C"); var late = Def("d", "D", "D");
        fakes["a"].Value = fakes["a"].AppliedValue;
        compatible["c"] = false;
        var ctx = Ctx(on, off, not);
        var read = CatalogViewModel.ReadAll(ctx);
        Assert.Equal(new[] { RowStatus.Applied, RowStatus.NotApplied, RowStatus.NotCompatible }, new[] { "a", "b", "c" }.Select(i => read[i].Status));
        fakes["a"].Value = "7"; // would show if the rows read for themselves
        ctx.Catalog.Tweaks.Add(late); // no reading for it: read on the spot
        var c = new CatalogViewModel(ctx, loc, runner, null, read);
        Assert.Equal(new[] { RowStatus.Applied, RowStatus.NotApplied, RowStatus.NotCompatible, RowStatus.NotApplied }, c.Rows.Select(r => r.Status));
        c.RefreshAll.Execute(null); await c.Refreshing;
        Assert.Equal(RowStatus.NotApplied, c.Rows[0].Status);
    }

    [Fact]
    public void ReadAll_AFailedRead_MarksOnlyThatRow()
    {
        Directory.CreateDirectory(dir);
        File.WriteAllText(backup.MachineFile, "{");
        var bad = Def("a", "A", "A"); var fine = Def("b", "B", "B");
        fakes["b"].Value = fakes["b"].AppliedValue; // applied: no need to look at the broken backup
        var ctx = Ctx(bad, fine);
        var c = new CatalogViewModel(ctx, loc, runner, null, CatalogViewModel.ReadAll(ctx));
        Assert.Equal(new[] { RowStatus.Error, RowStatus.Applied }, c.Rows.Select(r => r.Status));
        Assert.True(c.Rows[0].HasError);
        Assert.Contains(log, l => l.Contains("error | a"));
    }

    class SlowOnce : OpTicX.Engine.SystemAccess.ICommandRunner
    {
        int calls;
        public OpTicX.Engine.SystemAccess.CommandResult Run(string exe, string args) =>
            ++calls == 1 ? throw new TimeoutException() : new OpTicX.Engine.SystemAccess.CommandResult { Output = "ok" };
    }

    [Fact]
    public void PowerShellListing_ATimeoutIsNotRemembered()
    {
        var cmd = new SlowOnce();
        Assert.Throws<TimeoutException>(() => PowerShellCache.Listing(cmd, "x"));
        Assert.Equal("ok", PowerShellCache.Listing(cmd, "x").Output);
    }

    [Fact]
    public void DrawingLoss_OnlyTheRenderThreadFailure()
    {
        var lost = new System.Runtime.InteropServices.COMException("x", unchecked((int)0x88980406));
        Assert.True(DrawingLoss.Is(lost));
        Assert.True(DrawingLoss.Is(new InvalidOperationException("y", lost)));
        Assert.False(DrawingLoss.Is(new System.Runtime.InteropServices.COMException("x", unchecked((int)0x80004005))));
        Assert.False(DrawingLoss.Is(new InvalidOperationException("y")));
    }

    [Fact]
    public async Task RefreshAll_DropsCachedPowerShellListings()
    {
        var cmd = new FakeCommandRunner();
        var ctx = Ctx(Def("a", "A", "A"));
        ctx.Commands = cmd;
        PowerShellCache.Listing(cmd, "x");
        var c = new CatalogViewModel(ctx, loc, runner); c.RefreshAll.Execute(null); await c.Refreshing;
        PowerShellCache.Listing(cmd, "x");
        Assert.Equal(2, cmd.Calls.Count);
    }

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
        Assert.True(bad.HasError);
        Assert.False(bad.IsOn); // follows the detected state, not applied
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
    public async Task Row_Action_AlwaysApplies()
    {
        var r = Row(Def("a", "A", "A", type: "action"));
        await r.ToggleAsync(); await r.ToggleAsync();
        Assert.Equal("0", fakes["a"].Value);
    }

    [Fact]
    public async Task Row_RevertThrows_SwitchStaysOn_NextToggleRetriesRevert()
    {
        var change = new FlakyChange("k-a");
        var r = Row(Def("a", "A", "A", change: change));
        await r.ToggleAsync();
        change.Fail = true;
        await r.ToggleAsync();
        Assert.True(r.IsOn);
        Assert.True(r.HasError);
        Assert.Contains("boom", r.ErrorMessage);
        change.Fail = false;
        await r.ToggleAsync();
        Assert.Equal("7", change.Value);
        Assert.False(r.IsOn);
        Assert.False(r.HasError);
    }

    [Fact]
    public async Task Row_ClickWhileBusy_Ignored_ReraisesIsOn_NoRefresh()
    {
        var gate = new TaskCompletionSource<bool>();
        var busy = new OperationRunner(a => gate.Task);
        var r = Row(Def("a", "A", "A"), busy);
        var running = busy.RunAsync(() => { });
        Assert.False(r.Toggle.CanExecute(null));
        var changed = new List<string>();
        r.PropertyChanged += (s, e) => changed.Add(e.PropertyName);
        fakes["a"].Value = "0"; // the running op changed the system; the ignored click must not re-read it
        await r.ToggleAsync();
        Assert.Contains(nameof(TweakRowViewModel.IsOn), changed);
        Assert.Equal(RowStatus.NotApplied, r.Status);
        Assert.Equal(0, fakes["a"].Writes);
        gate.SetResult(true);
        await running;
        Assert.True(r.Toggle.CanExecute(null));
    }

    [Fact]
    public void Catalog_CorruptBackup_BuildsWithErrorRows()
    {
        Directory.CreateDirectory(dir);
        File.WriteAllText(backup.MachineFile, "{");
        var c = Cat(Def("a", "A", "A"), Def("b", "B", "B"));
        Assert.All(c.Rows, r => Assert.Equal(RowStatus.Error, r.Status));
        Assert.All(c.Rows, r => Assert.True(r.HasError));
        Assert.Contains(log, l => l.Contains("error | a"));
    }

    [Fact]
    public async Task Catalog_RefreshAll_RereadsState_SkipsWhileBusy()
    {
        var c = Cat(Def("a", "A", "A"));
        var row = c.Rows[0];
        await row.ToggleAsync();
        fakes["a"].Value = "7";
        c.RefreshAll.Execute(null); await c.Refreshing;
        Assert.Equal(RowStatus.RevertedByWindows, row.Status);
        var gate = new TaskCompletionSource<bool>();
        var busy = new OperationRunner(a => gate.Task);
        var c2 = new CatalogViewModel(Ctx(Def("b", "B", "B")), loc, busy);
        var running = busy.RunAsync(() => { });
        fakes["b"].Value = "0";
        c2.RefreshAll.Execute(null);
        Assert.Equal(RowStatus.NotApplied, c2.Rows[0].Status);
        gate.SetResult(true);
        await running;
    }

    // Reading everything takes a second: what the user switches meanwhile must not go back to how it was.
    [Fact]
    public async Task Catalog_RefreshAll_DoesNotUndoWhatTheUserSwitchedMeanwhile()
    {
        var c = Cat(Def("a", "A", "A"), Def("b", "B", "B"));
        c.RefreshAll.Execute(null);
        c.Rows[0].Show(new TweakReading { Status = RowStatus.Applied }); // newer than the reading that is under way
        await c.Refreshing;
        Assert.Equal(new[] { RowStatus.Applied, RowStatus.NotApplied }, c.Rows.Select(r => r.Status));
    }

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
    public async Task Catalog_Lab_AndTurningOneOnRefreshesItsGroup()
    {
        var a = Def("a", "A", "A"); var b = Def("b", "B", "B");
        foreach (var d in new[] { a, b }) { d.Experimental = true; d.Exclusive = "timers"; }
        var ctx = Ctx(a, b, Def("d", "D", "D")); ctx.Engine.Tweaks = ctx.Catalog.Tweaks;
        var c = new CatalogViewModel(ctx, loc, runner) { Filter = CatalogFilter.Lab };
        Assert.Equal(new[] { "a", "b" }, Ids(c));
        await c.Rows[0].ToggleAsync(); Assert.True(c.Rows[0].IsOn);
        await c.Rows[1].ToggleAsync(); await c.Refreshing;
        Assert.True(c.Rows[1].IsOn); Assert.Equal(RowStatus.NotApplied, c.Rows[0].Status);
    }

    [Fact]
    public void CategoryFilter_ShowsOnlyThatCategory()
    {
        var c = Cat(Def("a", "A", "A", cat: "gaming"), Def("b", "B", "B", cat: "network"));
        c.CategoryFilter = "network";
        Assert.Equal(new[] { "b" }, Ids(c));
        c.CategoryFilter = null;
        Assert.Equal(2, Ids(c).Count);
    }

    [Fact]
    public void CategoryAndSearch_Combine()
    {
        var c = Cat(Def("a", "Uno", "Uno", cat: "gaming"), Def("b", "Uno red", "Uno red", cat: "network"), Def("d", "Dos", "Dos", cat: "network"));
        c.CategoryFilter = "network"; c.Search = "uno";
        Assert.Equal(new[] { "b" }, Ids(c));
    }

    [Fact]
    public void Categories_AreDistinctInCatalogOrder()
    {
        var c = Cat(Def("a", "A", "A", cat: "network"), Def("b", "B", "B", cat: "gaming"), Def("d", "D", "D", cat: "network"));
        Assert.Equal(new[] { "network", "gaming" }, c.Categories);
    }

    [Fact]
    public void CategoryIcon_EveryRealCategoryHasOwnGlyph()
    {
        var real = new[] { "apps", "gaming", "input", "network", "power", "privacy", "security", "services", "system" };
        var glyphs = real.Select(CatalogViewModel.CategoryIcon).ToList();
        Assert.Equal(9, glyphs.Distinct().Count());
        Assert.DoesNotContain(CatalogViewModel.CategoryIcon("zzz"), glyphs);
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

    [Fact]
    public void Catalog_HidesDnsCategory()
    {
        var c = Cat(Def("a", "A", "A", cat: "network"), Def("d", "D", "D", cat: "dns"));
        Assert.Equal(new[] { "a" }, Ids(c));
        Assert.Equal(new[] { "network" }, c.Categories);
        Assert.Equal(2, c.Rows.Count); // still there for Revert all and the Network page
    }
}
