using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using OpTicX.App.Infrastructure;
using OpTicX.App.ViewModels;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Engine;
using OpTicX.Engine.Install;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Tests.Fakes;
using Xunit;

public class ReviewFixture : AppRowsFixture
{
    protected readonly OperationRunner runner = new OperationRunner(a => { a(); return Task.CompletedTask; });
    protected int restorePoints;
    protected bool restoreOk = true;
    protected bool laptop;

    class ThrowingChange : FakeChange
    {
        public ThrowingChange(string k) : base(k, "7", "0", "1") { }
        public override void Write(string value) => throw new InvalidOperationException("boom");
    }

    // The engine resolves changes lazily, so swapping the fake after building the rows makes that tweak fail on write.
    protected void Break(string id) => fakes[id] = new ThrowingChange("k-" + id);

    protected readonly List<string> opened = new List<string>();
    protected static readonly InstallNotesText NotesText = LoadNotes();

    static InstallNotesText LoadNotes()
    {
        var root = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (root != null && !File.Exists(Path.Combine(root.FullName, "OpTicX.sln"))) root = root.Parent;
        return InstallNotesText.Load(Path.Combine(root.FullName, "catalog-notes", "install-notes.yml"));
    }

    protected string ProfilePath => Path.Combine(dir, "data", "profile.txt");

    protected List<TweakRowViewModel> RowsWithCtx(out CliContext ctx, params TweakDefinition[] defs)
    {
        var rows = Rows(defs);
        ctx = LastContext;
        ctx.System = new SystemInfo(22631, laptop, new List<string>());
        ctx.ProfileFile = ProfilePath;
        ctx.Activity = new ActivityLog(Path.Combine(dir, "activity.txt"));
        ctx.DesktopDir = Path.Combine(dir, "desktop");
        Directory.CreateDirectory(ctx.DesktopDir);
        ctx.NotesText = NotesText;
        ctx.CreateRestorePoint = (d, log) => { restorePoints++; return restoreOk; };
        return rows;
    }
}

public class ReviewViewModelTests : ReviewFixture
{
    ReviewViewModel Review(string profile, params TweakDefinition[] defs)
    {
        var rows = RowsWithCtx(out var ctx, defs);
        return new ReviewViewModel(profile, rows, ctx, runner, loc, opened.Add);
    }

    static ReviewItemViewModel Item(ReviewViewModel r, string id) =>
        r.Items.Cast<ReviewItemViewModel>().Single(i => i.Row.Tweak.Id == id);

    [Fact]
    public void ReviewApply_RunsBootGuard_AndMarksVersion()
    {
        var rows = RowsWithCtx(out var ctx, Def("a", "torneo"));
        var cmd = new FakeCommandRunner();
        ctx.Commands = cmd;
        ctx.Registry = new FakeRegistry();
        ctx.ReapplyFile = Path.Combine(dir, "data", "reapplied.txt");
        new ReviewViewModel("torneo", rows, ctx, runner, loc, opened.Add).Apply.Execute(null);
        Assert.Contains(cmd.Calls, c => c.Key == "reagentc.exe" && c.Value == "/enable");
        Assert.Equal(typeof(ReviewViewModel).Assembly.GetName().Version.ToString(3), File.ReadAllText(ctx.ReapplyFile).Trim());
    }

    [Fact]
    public void ReviewApply_TakesAPhotoOfBefore_NextToTheLog()
    {
        var rows = RowsWithCtx(out var ctx, Def("a", "torneo"));
        ctx.LogFile = Path.Combine(dir, "logs", "log.txt");
        new ReviewViewModel("torneo", rows, ctx, runner, loc, opened.Add).Apply.Execute(null);
        var photo = Assert.Single(OpTicX.Engine.Tools.Snapshots.All(Path.Combine(dir, "logs", "snapshots")));
        Assert.Equal("NotApplied", OpTicX.Engine.Tools.Snapshots.Load(photo)["option|a"]);
    }

    [Fact]
    public void LeaveOutPowerHungry_UnchecksOnlyWhatUsesMoreBattery()
    {
        var hungry = Def("h", "torneo"); hungry.Conditions = new List<string> { "laptop-warn" };
        var r = Review("torneo", Def("a", "torneo"), hungry);
        r.LeaveOutPowerHungry();
        Assert.True(Item(r, "a").IsChecked);
        Assert.False(Item(r, "h").IsChecked);
    }

    [Theory]
    [InlineData("hdd", false, false)] [InlineData("ssd", true, false)] [InlineData("m2", true, false)] [InlineData("flash", true, false)] [InlineData("nvme", true, true)]
    public void LeaveOutForDisk_UnchecksWhatDoesNotFitTheDisk(string disk, bool noHdd, bool nvme)
    {
        var s = Def("s", "torneo"); s.Conditions = new List<string> { "no-hdd-system" };
        var r = Review("torneo", Def("a", "torneo"), s, Def("nvme-x", "torneo"));
        r.LeaveOutForDisk(disk);
        Assert.True(Item(r, "a").IsChecked);
        Assert.Equal(noHdd, Item(r, "s").IsChecked);
        Assert.Equal(nvme, Item(r, "nvme-x").IsChecked);
    }

    [Fact]
    public void Review_OptInItem_UncheckedByDefault()
    {
        var r = Review("torneo", Def("a", "torneo"), Def("o", "torneo", optIn: true));
        Assert.True(Item(r, "a").IsChecked);
        Assert.False(Item(r, "o").IsChecked);
    }

    [Fact]
    public void Review_OptInItem_CanBeChecked_ThenApplied()
    {
        var r = Review("torneo", Def("o", "torneo", optIn: true));
        Item(r, "o").IsChecked = true;
        r.Apply.Execute(null);
        Assert.Equal(1, r.Result.Applied);
        Assert.Equal("0", fakes["o"].Value);
    }

    [Fact]
    public void Review_WritesOneProfileChangeActivity()
    {
        var r = Review("torneo", Def("a", "torneo"), Def("b", "torneo"));
        r.Apply.Execute(null);
        var e = Assert.Single(LastContext.Activity.ReadLast(10), x => x.Kind == ActivityKind.ProfileChange);
        Assert.Equal("torneo", e.Target);
        Assert.True(e.Ok);
        Assert.Equal("2 aplicadas, 0 revertidas", e.Detail);
    }

    [Fact]
    public async Task Review_Lists_ToApplyAndToRevert()
    {
        var rows = RowsWithCtx(out var ctx, Def("m1", "seguro"), Def("m2", "seguro"), Def("m3", "seguro"), Def("x1", "extremo"), Def("x2", "extremo"), Def("act", "extremo", "action"));
        await rows[0].ToggleAsync(); // member already applied: not listed
        await rows[3].ToggleAsync(); // applied non-member: revert
        await rows[5].ToggleAsync(); // action: never reverted
        var r = new ReviewViewModel("seguro", rows, ctx, runner, loc, opened.Add);
        Assert.Equal(2, r.ToApplyCount);
        Assert.Equal(1, r.ToRevertCount);
        Assert.Equal(3, r.TotalCount);
        Assert.Equal(3, r.CheckedCount);
        Assert.True(Item(r, "x1").IsRevert);
    }

    [Fact]
    public void Review_AppliedWithoutOriginal_NotListedForRevert()
    {
        var rows = RowsWithCtx(out var ctx, Def("m", "seguro"), Def("pre", "extremo"));
        fakes["pre"].Value = "0"; // already applied before OpTicX, nothing saved
        rows[1].Refresh();
        Assert.Equal(RowStatus.Applied, rows[1].Status);
        var r = new ReviewViewModel("seguro", rows, ctx, runner, loc, opened.Add);
        Assert.Equal(0, r.ToRevertCount);
        Assert.DoesNotContain(r.Items.Cast<ReviewItemViewModel>(), i => i.Row.Tweak.Id == "pre");
    }

    [Fact]
    public void Review_Unchecked_NotApplied()
    {
        var r = Review("seguro", Def("a", "seguro"), Def("b", "seguro"));
        Item(r, "b").IsChecked = false;
        Assert.Equal(1, r.CheckedCount);
        r.Apply.Execute(null);
        Assert.Equal("0", fakes["a"].Value);
        Assert.Equal("7", fakes["b"].Value);
    }

    [Fact]
    public void Review_Apply_CreatesRestorePointOnce_WritesProfileFile()
    {
        var r = Review("seguro", Def("a", "seguro"), Def("b", "seguro"));
        r.Apply.Execute(null);
        Assert.Equal(1, restorePoints);
        Assert.True(r.Result.RestorePointCreated);
        Assert.Equal("seguro", File.ReadAllText(ProfilePath));
    }

    [Fact]
    public void Review_Apply_OneFails_OthersContinue_ErrorListed()
    {
        var rows = RowsWithCtx(out var ctx, Def("a", "seguro"), Def("bad", "seguro"), Def("c", "seguro"));
        Break("bad");
        var r = new ReviewViewModel("seguro", rows, ctx, runner, loc, opened.Add);
        r.Apply.Execute(null);
        Assert.Equal(2, r.Result.Applied);
        Assert.Single(r.Result.Errors);
        Assert.Contains("bad", r.Result.Errors[0]);
        Assert.Equal("0", fakes["c"].Value);
        Assert.True(File.Exists(ProfilePath));
    }

    [Fact]
    public void Review_RestorePointFails_StillApplies_ResultSaysNoRestorePoint()
    {
        restoreOk = false;
        var r = Review("seguro", Def("a", "seguro"));
        r.Apply.Execute(null);
        Assert.False(r.Result.RestorePointCreated);
        Assert.Equal(1, r.Result.Applied);
    }

    [Fact]
    public void Review_LaptopWarning_AppendedForLaptopWarnTweakOnLaptop()
    {
        laptop = true;
        var warn = Def("w", "seguro");
        warn.Conditions = new List<string> { "laptop-warn" };
        warn.Tradeoff = new LocalizedText { Es = "t", En = "tradeoff" };
        var r = Review("seguro", warn, Def("n", "seguro"));
        Assert.Contains("tradeoff", Item(r, "w").Warning);
        Assert.Contains("laptop", Item(r, "w").Warning);
        Assert.DoesNotContain("laptop", Item(r, "n").Warning);
    }

    [Fact]
    public async Task Review_RevertItems_Revert_AndCount()
    {
        var rows = RowsWithCtx(out var ctx, Def("m", "seguro"), Def("x", "extremo"));
        await rows[1].ToggleAsync();
        var r = new ReviewViewModel("seguro", rows, ctx, runner, loc, opened.Add);
        r.Apply.Execute(null);
        Assert.Equal("7", fakes["x"].Value);
        Assert.Equal(1, r.Result.Reverted);
        Assert.Equal(1, r.Result.Applied);
        Assert.Equal(RowStatus.NotApplied, rows[1].Status);
    }

    [Fact]
    public void Review_RowsRefreshedAfterWork_NotOnWorker()
    {
        var inWork = false;
        var worker = new OperationRunner(a => { inWork = true; a(); inWork = false; return Task.CompletedTask; });
        var rows = RowsWithCtx(out var ctx, Def("a", "seguro"));
        var statusInWork = false;
        rows[0].PropertyChanged += (s, e) => { if (e.PropertyName == nameof(TweakRowViewModel.Status) && inWork) statusInWork = true; };
        var r = new ReviewViewModel("seguro", rows, ctx, worker, loc, opened.Add);
        r.Apply.Execute(null);
        Assert.False(statusInWork);
        Assert.Equal(RowStatus.Applied, rows[0].Status);
    }

    [Fact]
    public async Task Review_Cancel_DisabledWhileBusy()
    {
        var gate = new TaskCompletionSource<bool>();
        var busy = new OperationRunner(a => gate.Task);
        var rows = RowsWithCtx(out var ctx, Def("a", "seguro"));
        var r = new ReviewViewModel("seguro", rows, ctx, busy, loc);
        var raised = 0;
        r.Cancel.CanExecuteChanged += (s, e) => raised++;
        Assert.True(r.Cancel.CanExecute(null));
        var running = busy.RunAsync(() => { });
        Assert.False(r.Cancel.CanExecute(null));
        Assert.True(raised > 0);
        gate.SetResult(true);
        await running;
        Assert.True(r.Cancel.CanExecute(null));
    }

    [Fact]
    public void Review_Apply_DisabledWhenNothingChecked()
    {
        var r = Review("seguro", Def("a", "seguro"));
        var raised = 0;
        r.Apply.CanExecuteChanged += (s, e) => raised++;
        Item(r, "a").IsChecked = false;
        Assert.False(r.Apply.CanExecute(null));
        Assert.True(raised > 0);
        r.Apply.Execute(null);
        Assert.False(File.Exists(ProfilePath));
    }

    [Fact]
    public void NonMemberAppliedWithoutOriginal_ListedInNotRevertable_NotAnItem()
    {
        var rows = RowsWithCtx(out var ctx, Def("m", "seguro"), Def("pre", "extremo"));
        fakes["pre"].Value = "0";
        rows[1].Refresh();
        var r = new ReviewViewModel("seguro", rows, ctx, runner, loc, opened.Add);
        Assert.Equal(new[] { "pre" }, r.NotRevertable);
        Assert.DoesNotContain(r.Items.Cast<ReviewItemViewModel>(), i => i.Row.Tweak.Id == "pre");
    }

    [Fact]
    public void AfterApply_WritesNotesInAppLanguage_AndOpensThem()
    {
        loc.Language = "en";
        var r = Review("seguro", Def("a", "seguro"));
        r.Apply.Execute(null);
        var path = Path.Combine(dir, "desktop", "OpTicX notes.txt");
        Assert.True(File.Exists(path));
        Assert.Equal(new[] { path }, opened);
        Assert.Empty(r.Result.Errors);
        Assert.True(r.Result.NotesWritten);
    }

    [Fact]
    public void AfterApply_NotesFailure_AddsError_ResultStillShown()
    {
        var rows = RowsWithCtx(out var ctx, Def("a", "seguro"));
        ctx.NotesText = null;
        var r = new ReviewViewModel("seguro", rows, ctx, runner, loc, opened.Add);
        r.Apply.Execute(null);
        Assert.True(r.IsDone);
        Assert.Equal(1, r.Result.Applied);
        Assert.StartsWith("notes: ", Assert.Single(r.Result.Errors));
        Assert.Empty(opened);
        Assert.False(r.Result.NotesWritten);
    }

    class AppxLikeChange : FakeChange
    {
        public AppxLikeChange() : base("k-appx", "7", "0", "1") { }
        public override void Write(string value) => throw new InvalidOperationException("No copy of X left on the system: reinstala la app desde Microsoft Store");
    }

    [Fact]
    public void AppxRevertWithoutCopy_ErrorShowsStoreMessagePerApp()
    {
        var rows = RowsWithCtx(out var ctx, Def("appx", "seguro"));
        fakes["appx"] = new AppxLikeChange();
        var r = new ReviewViewModel("seguro", rows, ctx, runner, loc, opened.Add);
        r.Apply.Execute(null);
        Assert.Contains(r.Result.Errors, e => e.StartsWith("appx: ") && e.Contains("reinstala la app desde Microsoft Store"));
    }

    static readonly string[] Ladder = { "p0", "p1", "p2", "p3", "p4" };

    public static IEnumerable<object[]> Pairs() =>
        from a in Ladder from b in Ladder where a != b select new object[] { a, b };

    [Theory]
    [MemberData(nameof(Pairs))]
    public void SwitchMatrix_AllOrderedPairsOfFiveProfiles(string from, string to)
    {
        // Function i belongs to its own rank and every higher one (cumulative like the real catalog).
        var defs = Ladder.Select((p, i) => new TweakDefinition
        {
            Id = "f" + i, Category = "c", Risk = "low", Type = "toggle",
            Profiles = Ladder.Skip(i).ToList(),
            Name = new LocalizedText { Es = "f" + i, En = "f" + i }, Does = new LocalizedText { Es = "x", En = "x" },
        }).ToArray();
        var rows = RowsWithCtx(out var ctx, defs);
        foreach (var d in defs.Where(d => d.Profiles.Contains(from))) ctx.Engine.Apply(d);
        foreach (var row in rows) row.Refresh();
        var r = new ReviewViewModel(to, rows, ctx, runner, loc, opened.Add);
        r.Apply.Execute(null);
        Assert.Empty(r.Result.Errors);
        foreach (var d in defs)
            Assert.Equal(d.Profiles.Contains(to) ? TweakState.Applied : TweakState.NotApplied, ctx.Engine.Detect(d));
    }

    [Theory]
    [MemberData(nameof(Pairs))]
    public void Preview_MatchesReviewSelection(string from, string to)
    {
        var defs = Ladder.Select((p, i) => new TweakDefinition
        {
            Id = "f" + i, Category = "c", Risk = "low", Type = "toggle",
            Profiles = Ladder.Skip(i).ToList(),
            Name = new LocalizedText { Es = "f" + i, En = "f" + i }, Does = new LocalizedText { Es = "x", En = "x" },
        }).ToArray();
        var rows = RowsWithCtx(out var ctx, defs);
        foreach (var d in defs.Where(d => d.Profiles.Contains(from))) ctx.Engine.Apply(d);
        foreach (var row in rows) row.Refresh();
        var r = new ReviewViewModel(to, rows, ctx, runner, loc, opened.Add);
        var pvm = new ProfilesViewModel(rows, ctx, runner, loc) { SelectedPreview = to };
        var items = r.Items.Cast<ReviewItemViewModel>().ToList();
        Assert.Equal(items.Where(i => !i.IsRevert).Select(i => i.Row.Tweak.Id).OrderBy(x => x), pvm.Preview.ToApply.Select(x => x.Tweak.Id).OrderBy(x => x));
        Assert.Equal(items.Where(i => i.IsRevert).Select(i => i.Row.Tweak.Id).OrderBy(x => x), pvm.Preview.ToRevert.Select(x => x.Tweak.Id).OrderBy(x => x));
        Assert.Equal(r.NotRevertable.OrderBy(x => x), pvm.Preview.NotRevertable.Select(x => x.Name).OrderBy(x => x));
    }

    [Fact]
    public void Review_ButtonText_ES()
    {
        var defs = Enumerable.Range(0, 32).Select(i => Def("t" + i, "seguro")).ToArray();
        var r = Review("seguro", defs);
        Item(r, "t0").IsChecked = false;
        loc.Language = "es";
        Assert.Equal("Aplicar 31 de 32", r.ApplyText);
    }
}
