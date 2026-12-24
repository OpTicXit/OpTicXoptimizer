using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using OpTicX.App.Infrastructure;
using OpTicX.App.ViewModels;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Engine;
using Xunit;

public class MainViewModelTests
{
    static Localizer Loc() => new Localizer(Path.Combine(Path.GetTempPath(), "opticx-" + Path.GetRandomFileName(), "language.txt"), new CultureInfo("en-US"));

    [Theory, InlineData(true, true), InlineData(false, false)]
    public void ALaptopHoldingTheCardBack_IsToldAndKept(bool laptop, bool listens)
    {
        var dir = Path.Combine(Path.GetTempPath(), "opticx-" + Path.GetRandomFileName()); Directory.CreateDirectory(dir);
        var ctx = MainWindowSmokeTests.FakeCtx(dir); ctx.System = new OpTicX.Engine.SystemAccess.SystemInfo(26100, laptop, new List<string> { "nvidia" });
        System.Threading.SynchronizationContext.SetSynchronizationContext(null); // the notice comes at once, not posted
        ulong ns = 0; var now = System.DateTime.Now; ctx.BrakeFile = Path.Combine(dir, "brake.txt");
        ctx.Brake = new OpTicX.Engine.SystemAccess.BrakeWatch(() => true, () => false, () => ns, null, () => now);
        var vm = new MainViewModel(() => ctx, Loc()); var said = new List<string>(); vm.Notice += (t, x) => said.Add(t + "|" + x);
        for (var i = 0; i < 4; i++) { ctx.Brake.Tick(); now = now.AddSeconds(5); ns += 5_000_000_000; }
        Assert.Equal(listens ? 1 : 0, said.Count); Assert.Equal(listens, File.Exists(ctx.BrakeFile));
        if (listens) Assert.Equal(15, OpTicX.Engine.SystemAccess.BrakeFile.Read(ctx.BrakeFile).Seconds);
        vm.EndLive();
    }

    static MainViewModel ImportantUpdateVm(string profile, string marker, List<string> calls)
    {
        var dir = Path.Combine(Path.GetTempPath(), "opticx-" + Path.GetRandomFileName());
        Directory.CreateDirectory(dir);
        var ctx = MainWindowSmokeTests.FakeCtx(dir);
        ctx.ReapplyFile = Path.Combine(dir, "reapplied.txt");
        if (profile != null) File.WriteAllText(ctx.ProfileFile, profile);
        if (marker != null) File.WriteAllText(ctx.ReapplyFile, marker);
        return new MainViewModel(() => ctx, Loc(), reapply: (c, v, text) => { calls.Add(v.ToString(3) + "|" + text); return new OpTicX.Engine.Install.ReapplyResult { RestartRequested = true }; });
    }

    [Fact]
    public async System.Threading.Tasks.Task ImportantUpdate_Due_RunsReapplyOnce_AndAsksForRestart()
    {
        var calls = new List<string>();
        var vm = ImportantUpdateVm("competitivo", "0.6.3", calls);
        Assert.True(await vm.RunImportantUpdateAsync());
        Assert.Single(calls);
        Assert.EndsWith("|Reapply.Restart", calls[0]); // no resources loaded: the key comes back
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("competitivo", "0.7.0")]
    public async System.Threading.Tasks.Task ImportantUpdate_NotDue_DoesNothing(string profile, string marker)
    {
        var calls = new List<string>();
        var vm = ImportantUpdateVm(profile, marker, calls);
        Assert.False(await vm.RunImportantUpdateAsync());
        Assert.Empty(calls);
    }

    static TweakDefinition Valid() => new TweakDefinition
    {
        Id = "t1", Group = "g", Category = "gaming", Risk = "low", Type = "toggle",
        Profiles = new List<string> { "seguro", "competitivo", "extremo", "torneo", "hardcore" },
        Name = new LocalizedText { Es = "n", En = "n" },
        Does = new LocalizedText { Es = "d", En = "d" },
        Tradeoff = new LocalizedText(),
        Changes = new List<ChangeSpec> { new ChangeSpec { Registry = new RegistrySpec { Path = @"HKCU\Software\X", Name = "v", Kind = "dword", Applied = "0", Default = "1" } } }
    };

    [Theory]
    [InlineData("same", false)]      // an update that leaves the profile alone stays on Home, even with settings pending
    [InlineData("text", false)]      // new wording is not a change
    [InlineData("value", true)]
    [InlineData("added", true)]
    [InlineData("other", false)]     // changed, but only in a higher profile
    [InlineData("first", false)]     // nothing recorded yet
    public void AfterUpdate_OpensTheProfileReview_OnlyIfTheProfileChanged(string what, bool opens)
    {
        var dir = Path.Combine(Path.GetTempPath(), "opticx-" + Path.GetRandomFileName());
        Directory.CreateDirectory(dir);
        var ctx = MainWindowSmokeTests.FakeCtx(dir);
        ctx.ProfileSeenFile = Path.Combine(dir, "profile-seen.txt");
        File.WriteAllText(ctx.ProfileFile, "competitivo");
        var pending = ctx.Catalog.Tweaks.First(t => t.Type == "toggle" && t.Profiles.Contains("competitivo") && t.Changes[0].Registry != null);
        var before = Valid(); var after = Valid();
        before.Id = after.Id = "update-test"; before.Changes[0].Registry.Path = after.Changes[0].Registry.Path = @"HKCU\Software\UpdateTest";
        if (what == "text") after.Name.En = "other words";
        if (what == "value") after.Changes[0].Registry.Applied = "2";
        if (what == "added") after.Changes.Add(new ChangeSpec { Registry = new RegistrySpec { Path = @"HKCU\Software\UpdateTest", Name = "w", Kind = "dword", Applied = "0", Default = "1" } });
        if (what == "other") { before.Profiles = new List<string> { "hardcore" }; after.Profiles = new List<string> { "torneo", "hardcore" }; }
        var rest = ctx.Catalog.Tweaks.ToList();
        if (what != "first") OpTicX.Engine.Install.ProfileSeen.Save(ctx.ProfileSeenFile, new Catalog { Tweaks = rest.Concat(new[] { before }).ToList() });
        ctx.Catalog = new Catalog { Tweaks = rest.Concat(new[] { after }).ToList() };
        var vm = new MainViewModel(() => ctx, Loc());
        Assert.True(vm.IsLoaded);
        Assert.NotEqual(RowStatus.Applied, vm.Catalog.Rows.First(r => r.Tweak.Id == pending.Id).Status);
        vm.OnStartupArgs(new[] { OpTicX.Engine.Update.SelfUpdate.AfterUpdateArg });
        Assert.Equal(opens, (vm.CurrentContent as ProfilesViewModel)?.Review != null);
        Assert.False(OpTicX.Engine.Install.ProfileSeen.Changed(ctx.ProfileSeenFile, ctx.Catalog, "competitivo")); // noted: the next start says nothing
    }

    [Theory]
    [InlineData("added", true)]
    [InlineData("old-file", false)] // written by a version without the list: never restart on a guess
    [InlineData("same", false)]
    public async System.Threading.Tasks.Task Update_ThatAddsProfileSettings_AppliesThemAndRestarts_Once(string what, bool restarts)
    {
        var dir = Path.Combine(Path.GetTempPath(), "opticx-" + Path.GetRandomFileName());
        Directory.CreateDirectory(dir);
        var ctx = MainWindowSmokeTests.FakeCtx(dir);
        ctx.ProfileSeenFile = Path.Combine(dir, "profile-seen.txt");
        File.WriteAllText(ctx.ProfileFile, "competitivo");
        var extra = Valid(); extra.Id = "new-in-profile"; extra.Changes[0].Registry.Path = @"HKCU\Software\NewInProfile";
        var rest = ctx.Catalog.Tweaks.ToList();
        OpTicX.Engine.Install.ProfileSeen.Save(ctx.ProfileSeenFile, new Catalog { Tweaks = what == "same" ? rest.Concat(new[] { extra }).ToList() : rest });
        if (what == "old-file") File.WriteAllLines(ctx.ProfileSeenFile, File.ReadAllLines(ctx.ProfileSeenFile).Select(l => l.Split('|')[0]));
        ctx.Catalog = new Catalog { Tweaks = rest.Concat(new[] { extra }).ToList() };
        var calls = new List<string>();
        var vm = new MainViewModel(() => ctx, Loc())
        {
            ApplyAdded = (c, added, p, v, t) => { calls.Add(p + ":" + string.Join(",", added)); return new OpTicX.Engine.Install.ReapplyResult { Applied = 1, RestartRequested = true }; }
        };
        Assert.True(vm.IsLoaded, string.Join(";", vm.LoadErrors));
        Assert.Equal(restarts ? 1 : 0, OpTicX.Engine.Install.ProfileSeen.Added(ctx.ProfileSeenFile, ctx.Catalog, "competitivo")?.Count ?? 0);
        Assert.Equal(restarts, await vm.RunImportantUpdateAsync());
        Assert.Equal(restarts ? new[] { "competitivo:new-in-profile" } : new string[0], calls);
        Assert.False(await vm.RunImportantUpdateAsync()); // noted before the restart: no loop
        Assert.Equal(restarts ? 1 : 0, calls.Count);
    }

    static CliContext Ctx(TweakDefinition t) => new CliContext { Catalog = new Catalog { Tweaks = new List<TweakDefinition> { t } } };

    [Fact]
    public void Navigate_AwayFromLiveScreen_StopsSampling()
    {
        var live = new OpTicX.Engine.SystemAccess.LiveReadings(new OpTicX.Engine.Tests.Fakes.FakeCounters(), () => new List<OpTicX.Engine.SystemAccess.DriveUsage>(), (_, a) => new MemoryStream());
        var vm = new MainViewModel(() => LiveCtx(), Loc(), liveFactory: () => live);
        var _ = vm.CurrentContent; vm.ResumeLive();
        Assert.True(live.IsRunning);
        vm.Navigate.Execute(Page.Overclock); Assert.True(live.IsRunning);   // Home -> Overclock keeps sampling
        vm.PauseLive(); Assert.False(live.IsRunning);                      // minimise
        vm.ResumeLive(); Assert.True(live.IsRunning);
        vm.Navigate.Execute(Page.Catalog); Assert.False(live.IsRunning);   // Overclock -> Catalog stops
        vm.Navigate.Execute(Page.Home); Assert.True(live.IsRunning);
        vm.Navigate.Execute(Page.Catalog); Assert.False(live.IsRunning);
    }

    [Fact]
    public void Main_MonitorPage_IsNotSoon_AndLeavingItStopsLive()
    {
        var live = new OpTicX.Engine.SystemAccess.LiveReadings(new OpTicX.Engine.Tests.Fakes.FakeCounters(), () => new List<OpTicX.Engine.SystemAccess.DriveUsage>(), (_, a) => new MemoryStream());
        var vm = new MainViewModel(() => LiveCtx(), Loc(), liveFactory: () => live);
        vm.Navigate.Execute(Page.Catalog);
        Assert.False(live.IsRunning);
        vm.Navigate.Execute(Page.Monitor);
        Assert.IsType<MonitorViewModel>(vm.CurrentContent);
        Assert.True(live.IsRunning);
        vm.Navigate.Execute(Page.Network);
        Assert.False(live.IsRunning);
    }

    [Fact]
    public void Main_BiosPage_IsNotSoon()
    {
        var vm = new MainViewModel(() => LiveCtx(), Loc());
        vm.Navigate.Execute(Page.Bios);
        Assert.IsType<BiosViewModel>(vm.CurrentContent);
    }

    static CliContext LiveCtx()
    {
        var c = Ctx(Valid());
        c.Hardware = new FakeHw(); c.OverclockContent = new OpTicX.Engine.Overclock.OverclockContent();
        return c;
    }

    [Fact]
    public void Main_ValidCatalog_Loaded()
    {
        var vm = new MainViewModel(() => Ctx(Valid()), Loc());
        Assert.True(vm.IsLoaded);
        Assert.Empty(vm.LoadErrors);
    }

    [Fact]
    public void Main_InvalidCatalog_NotLoadedWithErrors()
    {
        var t = Valid(); t.Name.Es = null;
        var vm = new MainViewModel(() => Ctx(t), Loc());
        Assert.False(vm.IsLoaded);
        Assert.NotEmpty(vm.LoadErrors);  Assert.Equal(SystemState.Error, vm.State);
    }

    [Fact]
    public void Main_EmptyCatalog_NotLoaded()
    {
        var vm = new MainViewModel(() => new CliContext { Catalog = new Catalog() }, Loc());
        Assert.False(vm.IsLoaded);
        Assert.NotEmpty(vm.LoadErrors);  Assert.Equal(SystemState.Error, vm.State);
    }

    [Fact]
    public void Main_LoaderThrows_NotLoaded()
    {
        var vm = new MainViewModel(() => throw new DirectoryNotFoundException("catalog"), Loc());
        Assert.False(vm.IsLoaded);
        Assert.Contains("catalog", vm.LoadErrors[0]);
    }

    [Fact]
    public void Main_Navigate_ChangesPage()
    {
        var vm = new MainViewModel(() => Ctx(Valid()), Loc());
        vm.Navigate.Execute(Page.Settings);
        Assert.Equal(Page.Settings, vm.CurrentPage);
    }

    [Fact]
    public void Main_StatusBar_CountsAppliedRows_AndToolPagesOpenOnce()
    {
        var vm = new MainViewModel(() => Ctx(Valid()), Loc());
        Assert.Equal(vm.Catalog.Rows.Count(r => r.IsOn), vm.AppliedCount);
        Assert.Equal(vm.AppliedCount == 0 ? "Bar.None" : "Bar.Applied", vm.StatusText); // keys: the Localizer has no resources here
        Assert.NotNull(vm.RevertAll);
        vm.Navigate.Execute(Page.Privacy);
        Assert.IsType<CatalogSliceViewModel>(vm.CurrentContent);
        Assert.Same(vm.CurrentContent, ((System.Func<object>)(() => { vm.Navigate.Execute(Page.Home); vm.Navigate.Execute(Page.Privacy); return vm.CurrentContent; }))());
    }

    [Fact]
    public void Main_NotLoaded_ToolPagesDoNotOpen()
    {
        var vm = new MainViewModel(() => throw new DirectoryNotFoundException("catalog"), Loc());
        Assert.False(vm.Navigate.CanExecute(Page.Privacy));
        Assert.Equal("Bar.None", vm.StatusText);
    }

    [Fact]
    public void Main_NotLoaded_NavigateHasNoEffect()
    {
        var vm = new MainViewModel(() => throw new DirectoryNotFoundException("catalog"), Loc());
        Assert.False(vm.Navigate.CanExecute(Page.Catalog));
        vm.Navigate.Execute(Page.Catalog);
        Assert.Equal(Page.Home, vm.CurrentPage);
    }

    [Fact]
    public void Navigate_drivers_builds_drivers_page()
    {
        var ctx = Ctx(Valid());
        ctx.DriverStore = new OpTicX.Engine.Drivers.DriverStoreReader(new OpTicX.Engine.Tests.Fakes.FakeRegistry());
        ctx.DriverNotes = OpTicX.Engine.Drivers.DriverNotes.From(null);
        ctx.DriverCleaner = new OpTicX.Engine.Drivers.DriverCleaner(new OpTicX.Engine.Tests.Fakes.FakeCommandRunner(),
            Path.Combine(Path.GetTempPath(), "opticx-main-" + Path.GetRandomFileName()), (n, l) => true, null);
        var vm = new MainViewModel(() => ctx, Loc());
        vm.Navigate.Execute(Page.Drivers);
        Assert.IsType<DriversViewModel>(vm.CurrentContent);
    }

    [Fact]
    public void Navigate_drivers_without_engine_pieces_has_no_content()
    {
        var vm = new MainViewModel(() => Ctx(Valid()), Loc());
        vm.Navigate.Execute(Page.Drivers);
        Assert.Null(vm.CurrentContent);
    }
    class NoHardware : OpTicX.Engine.Overclock.IHardwareSource { public OpTicX.Engine.Overclock.HardwareInfo Read() => new OpTicX.Engine.Overclock.HardwareInfo(); }

    [Fact]
    public void Navigate_overclock_builds_page()
    {
        var ctx = Ctx(Valid());
        ctx.Hardware = new NoHardware();
        ctx.OverclockContent = OpTicX.Engine.Overclock.OverclockContent.Empty;
        var vm = new MainViewModel(() => ctx, Loc());
        vm.Navigate.Execute(Page.Overclock);
        Assert.IsType<OverclockViewModel>(vm.CurrentContent);
    }

    [Fact]
    public void Navigate_overclock_without_engine_pieces_has_no_content()
    {
        var vm = new MainViewModel(() => Ctx(Valid()), Loc());
        vm.Navigate.Execute(Page.Overclock);
        Assert.Null(vm.CurrentContent);
    }

    // ---- shell state: engine-backed rows ----
    class ThrowingRead : OpTicX.Engine.Changes.IChange
    {
        public string Key => "bad"; public OpTicX.Engine.Changes.Scope Scope => OpTicX.Engine.Changes.Scope.Machine;
        public string AppliedValue => "0"; public string DefaultValue => "1";
        public bool TargetExists() => true;
        public string ReadCurrent() => throw new System.InvalidOperationException("boom");
        public void Write(string value) { }
    }

    readonly string shellDir = Path.Combine(Path.GetTempPath(), "opticx-shell-" + Path.GetRandomFileName());
    readonly Dictionary<string, OpTicX.Engine.Changes.IChange> shellChanges = new Dictionary<string, OpTicX.Engine.Changes.IChange>();

    TweakDefinition Def(string id) { var t = Valid(); t.Id = id; t.Changes[0].Registry.Name = "v" + id; return t; }

    CliContext EngineCtx(params TweakDefinition[] defs) => new CliContext
    {
        Catalog = new Catalog { Tweaks = new List<TweakDefinition>(defs) },
        Engine = new TweakEngine(new OpTicX.Engine.Backup.BackupStore(Path.Combine(shellDir, "m.json"), Path.Combine(shellDir, "u.json")),
            t => new[] { shellChanges[t.Id] }, t => true, s => { }, () => false),
    };

    // Applied then reverted by "Windows" (value back to original) while a backup exists.
    TweakDefinition Reverted(string id)
    {
        var f = new OpTicX.Engine.Tests.Fakes.FakeChange("k-" + id, "7", "0", "1"); shellChanges[id] = f;
        var d = Def(id); return d;
    }

    CliContext RevertedCtx(bool withError)
    {
        var a = Reverted("a"); var defs = new List<TweakDefinition> { a };
        var ctx = EngineCtx();
        if (withError) { var b = Def("b"); shellChanges["b"] = new ThrowingRead(); defs.Add(b); }
        ctx.Catalog = new Catalog { Tweaks = defs };
        ctx.Engine.Apply(a);
        ((OpTicX.Engine.Tests.Fakes.FakeChange)shellChanges["a"]).Value = "7";
        return ctx;
    }

    [Fact]
    public void CatalogCards_CanOpenTheirSetupPage()
    {
        var vm = new MainViewModel(() => RevertedCtx(false), Loc());
        vm.Catalog.Go.Execute(Page.Power);
        Assert.Equal(Page.Power, vm.CurrentPage);
    }

    [Fact]
    public void State_ErrorBeatsReview()
    {
        var vm = new MainViewModel(() => RevertedCtx(true), Loc());
        Assert.Equal(SystemState.Error, vm.State);
        Assert.Equal(2, vm.NotificationCount);
    }

    [Fact]
    public void State_ReviewWhenOnlyReverted()
    {
        var vm = new MainViewModel(() => RevertedCtx(false), Loc());
        Assert.Equal(SystemState.Review, vm.State);
        Assert.Equal(1, vm.NotificationCount);
    }

    [Fact]
    public void State_StableWhenClean()
    {
        shellChanges["x"] = new OpTicX.Engine.Tests.Fakes.FakeChange("k-x", "7", "0", "1");
        var vm = new MainViewModel(() => EngineCtx(Def("x")), Loc());
        Assert.Equal(SystemState.Stable, vm.State);
        Assert.Equal(0, vm.NotificationCount);
    }

    [Fact]
    public void RowStatusChange_RaisesStateAndCount()
    {
        var vm = new MainViewModel(() => RevertedCtx(false), Loc());
        Assert.Equal(1, vm.NotificationCount);
        var raised = new List<string>();
        vm.PropertyChanged += (s, e) => raised.Add(e.PropertyName);
        ((OpTicX.Engine.Tests.Fakes.FakeChange)shellChanges["a"]).Value = "0"; // back to applied
        vm.Catalog.Rows[0].Refresh();
        Assert.Contains("State", raised);
        Assert.Contains("NotificationCount", raised);
        Assert.Equal(SystemState.Stable, vm.State);
    }

    [Fact]
    public void Search_OpensCatalogWithText()
    {
        shellChanges["x"] = new OpTicX.Engine.Tests.Fakes.FakeChange("k-x", "7", "0", "1");
        var vm = new MainViewModel(() => EngineCtx(Def("x")), Loc());
        vm.SearchText = "zzz-no-match";
        vm.Search.Execute(null);
        Assert.Equal(Page.Catalog, vm.CurrentPage);
        Assert.Equal("zzz-no-match", vm.Catalog.Search);
        Assert.Equal(CatalogFilter.All, vm.Catalog.Filter);
        Assert.Empty(vm.Catalog.View.Cast<object>());
    }

    [Fact]
    public void Notifications_PrefersErrorFilter()
    {
        var vm = new MainViewModel(() => RevertedCtx(true), Loc());
        vm.OpenNotifications.Execute(null);
        Assert.Equal(CatalogFilter.Error, vm.Catalog.Filter);
        Assert.Equal(Page.Catalog, vm.CurrentPage);
        var vm2 = new MainViewModel(() => RevertedCtx(false), Loc());
        vm2.OpenNotifications.Execute(null);
        Assert.Equal(CatalogFilter.RevertedByWindows, vm2.Catalog.Filter);
    }

    [Fact]
    public void OpenSettings_NavigatesToSettings()
    {
        var vm = new MainViewModel(() => Ctx(Valid()), Loc());
        vm.OpenSettings.Execute(null);
        Assert.Equal(Page.Settings, vm.CurrentPage);
    }

    [Fact]
    public void CatalogFilter_NewValuesFilterRows()
    {
        var vm = new MainViewModel(() => RevertedCtx(true), Loc());
        shellChanges["c"] = new OpTicX.Engine.Tests.Fakes.FakeChange("k-c", "7", "0", "1");
        var c = new CatalogViewModel(EngineCtx(Def("c")), Loc(), new OperationRunner());
        c.Filter = CatalogFilter.NotApplied; Assert.Single(c.View.Cast<object>());
        c.Filter = CatalogFilter.Error; Assert.Empty(c.View.Cast<object>());
        c.Filter = CatalogFilter.RevertedByWindows; Assert.Empty(c.View.Cast<object>());
        var m = vm.Catalog;
        m.Filter = CatalogFilter.Error; Assert.Equal("b", ((TweakRowViewModel)m.View.Cast<object>().Single()).Tweak.Id);
        m.Filter = CatalogFilter.RevertedByWindows; Assert.Equal("a", ((TweakRowViewModel)m.View.Cast<object>().Single()).Tweak.Id);
        m.Filter = CatalogFilter.NotApplied; Assert.Empty(m.View.Cast<object>());
    }
}

[Collection("ApplicationCurrent")]
public class MainWindowSmokeTests : System.IDisposable
{
    class Collector : System.Diagnostics.TraceListener
    {
        public readonly List<string> Msgs = new List<string>();
        public override void Write(string m) { }
        public override void WriteLine(string m) { lock (Msgs) Msgs.Add(m); }
    }

    static IEnumerable<T> Descend<T>(System.Windows.DependencyObject d) where T : System.Windows.DependencyObject
    {
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(d); i++)
        {
            var c = System.Windows.Media.VisualTreeHelper.GetChild(d, i);
            if (c is T t) yield return t;
            foreach (var x in Descend<T>(c)) yield return x;
        }
    }

    public void Dispose() { }

    static void CollectText(System.Windows.DependencyObject d, List<string> into)
    {
        if (d is System.Windows.Controls.TextBlock tb)
        {
            into.Add(tb.Text);
            foreach (var inl in tb.Inlines) if (inl is System.Windows.Documents.Run r) into.Add(r.Text);
        }
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(d); i++) CollectText(System.Windows.Media.VisualTreeHelper.GetChild(d, i), into);
    }

    // Real window XAML + theme + strings over a fake-engine context (no system detection). The Application is shut down
    // on the same STA thread so no dispatcher or Application.Current outlives the test.
    [Fact]
    public void MainWindow_LoadsWithoutBindingErrors_AndKeyPartsResolve() => Sta.Run(() =>
    {
        var listener = new Collector();
        var src = System.Diagnostics.PresentationTraceSources.DataBindingSource;
        src.Listeners.Add(listener); src.Switch.Level = System.Diagnostics.SourceLevels.Error;
        _ = IntroWindowTests.Played.Value; // needs WPF before this Application ends
        var app = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
        try
        {
            app.Resources.MergedDictionaries.Add(Sta.Load("Theme/Theme.xaml"));
            app.Resources.MergedDictionaries.Add(Sta.Load("Theme/Brand.xaml"));
            app.Resources.MergedDictionaries.Add(Sta.Load("Strings/Strings.es.xaml"));
            var dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "opticx-" + System.IO.Path.GetRandomFileName());
            var loc = new Localizer(System.IO.Path.Combine(dir, "language.txt"), new System.Globalization.CultureInfo("es-ES"));
            loc.Resource = k => app.TryFindResource(k) as string; // as App.xaml wires it
            System.IO.Directory.CreateDirectory(dir);
            System.IO.File.WriteAllLines(System.IO.Path.Combine(dir, "welcome.txt"), new[] { "profile=competitivo", "applied=12", "skipped=1", "errors=0", "boot=ok", "wallpaper=applied" });
            var vm = new MainViewModel(() => FakeCtx(dir), loc,
                liveFactory: () => new OpTicX.Engine.SystemAccess.LiveReadings(new OpTicX.Engine.Tests.Fakes.FakeCounters(), () => new List<OpTicX.Engine.SystemAccess.DriveUsage> { new OpTicX.Engine.SystemAccess.DriveUsage { Name = "C:\\", TotalBytes = 100L << 30, FreeBytes = 40L << 30 } }, (_, a) => new System.IO.MemoryStream()));
            var w = new OpTicX.App.MainWindow { DataContext = vm, ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = System.Windows.WindowStartupLocation.Manual, Left = -20000, Top = 0 };
            // The intro on its own thread, next to an app with the theme loaded and this thread busy with the window, as at start-up.
            System.Exception introFailed = null;
            var intro = new OpTicX.App.Infrastructure.IntroThread(e => introFailed = e);
            w.Show(); w.UpdateLayout();
            Pump();
            Assert.True(intro.Finished.Wait(8000)); intro.FadeOutAndClose(); System.Threading.Thread.Sleep(400);
            Assert.True(introFailed == null, introFailed?.ToString());
            Assert.Same(w, app.MainWindow); // the intro never counts as the app's window
            // Behind another program it lets go of the graphics card; in front it takes it back.
            w.Rest(); Assert.Equal(System.Windows.Interop.RenderMode.SoftwareOnly, w.DrawnWith);
            w.WakeUp(); Assert.Equal(System.Windows.Interop.RenderMode.Default, w.DrawnWith);
            var buttons = Descend<System.Windows.Controls.Button>(w).ToList();
            foreach (var g in Descend<OpTicX.App.Controls.NavGroup>(w).ToList()) // the menu opens one group at a time
            {
                g.IsOpen = true; w.UpdateLayout(); Pump();
                buttons = buttons.Union(Descend<System.Windows.Controls.Button>(w)).ToList();
            }
            var nav = buttons.Where(b => b.CommandParameter is Page).ToList();
            Assert.Equal(36, nav.Count); // every Page has its sidebar row (Home's duplicate tool row is gone)
            foreach (var n in new[] { "Red", "Privacidad", "Servicios", "Debloat", "Programas", "Arreglos", "Monitor en vivo", "BIOS", "Limpieza", "Diagnóstico", "Registro", "Revertir todo", "Plegar o desplegar el menú" })
                Assert.Contains(buttons, b => System.Windows.Automation.AutomationProperties.GetName(b) == n);
            Assert.All(nav, b => Assert.False(string.IsNullOrEmpty(System.Windows.Automation.AutomationProperties.GetName(b))));
            Assert.Equal(1280, w.Width);
            foreach (var n in new[] { "Minimizar", "Maximizar o restaurar", "Cerrar", "Notificaciones", "Abrir ajustes" })
                Assert.Contains(buttons, b => System.Windows.Automation.AutomationProperties.GetName(b) == n);
            Assert.NotNull(w.FindName("Toasts"));
            Assert.Contains(Descend<System.Windows.Controls.Border>(w), b => System.Windows.Automation.AutomationProperties.GetName(b) == "Sistema estable");
            // Home rows must really bind: storage (DriveUsage) and recent activity (ActivityEntry).
            var texts = new List<string>(); CollectText(w, texts);
            var all = string.Join("|", texts);
            Assert.True(all.Contains("C:\\"), all);
            Assert.Contains("act-ok", all);
            Assert.Contains("Falló", all);
            Assert.Contains("Correcto", all);
            foreach (var n in new[] { "Mostrar procesos" }) // Home tools, no longer placeholders
                Assert.Contains(buttons, b => System.Windows.Automation.AutomationProperties.GetName(b) == n);
            Assert.DoesNotContain(Descend<OpTicX.App.Controls.PendingCard>(w), c => c.Title == "Gestor de procesos");
            var dead = ScreenshotRender.WheelDeadPoints(app, out var tried);
            Assert.True(tried > (string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("OPTICX_WHEEL_PART")) ? 500 : 150) && dead.Count == 0, tried + " tried, dead " + dead.Count + ": " + string.Join(" ; ", dead.GroupBy(d => d.Split(' ')[0]).Select(g => g.Key + " " + g.Count() + " e.g. " + g.First() + " | " + g.Last())));
            // Catalog page: rendered title, row name, status/risk tags and every filter pill.
            vm.Navigate.Execute(Page.Catalog);
            w.UpdateLayout(); Pump();
            texts = new List<string>(); CollectText(w, texts);
            Assert.Contains("Centro de optimización", texts);
            Assert.Contains(texts, t => t.StartsWith("Explora, administra y aplica"));
            Assert.Contains("n", texts);            // tweak name from the fake catalog
            Assert.Contains(texts, t => t.StartsWith("Se omite"));  // tamper-off row: visible reason
            Assert.DoesNotContain(Descend<OpTicX.App.Controls.StatusTag>(w), t => t.IsVisible && Equals(t.Status, RowStatus.NotApplied)); // the switch already says so
            Assert.Contains("Riesgo bajo", texts);  // risk badge
            // «More information»: the row opens the panel, its command closes it, and leaving the page closes it too.
            var layer = (System.Windows.FrameworkElement)w.FindName("DetailsLayer"); Assert.False(layer.IsVisible);
            var rowButton = Descend<System.Windows.Controls.Button>(w).First(b => b.CommandParameter is TweakRowViewModel);
            rowButton.Command.Execute(rowButton.CommandParameter); w.UpdateLayout(); Pump();
            Assert.True(layer.IsVisible);
            var open = new List<string>(); CollectText(layer, open);
            Assert.Contains(((TweakRowViewModel)rowButton.CommandParameter).Name, open); Assert.Contains("Perfiles", open);
            vm.CloseDetails.Execute(null); w.UpdateLayout(); Assert.False(layer.IsVisible); Pump(); Assert.Empty(Descend<System.Windows.Controls.CheckBox>(layer));
            rowButton.Command.Execute(rowButton.CommandParameter); vm.Navigate.Execute(Page.Profiles); Assert.Null(vm.Details);
            vm.Navigate.Execute(Page.Catalog); w.UpdateLayout(); Pump();
            var names = Descend<System.Windows.Controls.Button>(w).Select(b => System.Windows.Automation.AutomationProperties.GetName(b)).ToList();
            foreach (var n in new[] { "Todas", "Aplicadas", "No aplicadas", "Riesgo alto", "Revertidas", "Error", "Gaming", "Seguridad" })
                Assert.True(names.Contains(n), n + " not in " + string.Join("|", names));
            // Profiles page: title, the five names, the active tag and the preview section naming a function.
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "profile.txt"), "competitivo");
            vm.Navigate.Execute(Page.Profiles);
            w.UpdateLayout(); Pump();
            var pvm = (ProfilesViewModel)vm.CurrentContent;
            pvm.SelectedPreview = "extremo";
            w.UpdateLayout(); Pump();
            texts = new List<string>(); CollectText(w, texts);
            Assert.Contains("Perfiles de rendimiento", texts);
            Assert.Contains(texts, t => t.StartsWith("Adapta Windows a tus necesidades"));
            foreach (var n in new[] { "Seguro", "Competitivo", "Extremo", "Torneo", "Hardcore" }) Assert.Contains(n, texts);
            Assert.Contains("Activo", texts);
            Assert.Contains("Qué cambiará", texts);
            Assert.Contains("n", texts); // function name in the preview list
            Assert.Contains("Gaming", texts); // localized category header in the preview
            Assert.Contains(texts, t => t.StartsWith("Sin riesgo")); // Prof.Desc.seguro
            var pnames = Descend<System.Windows.Controls.Button>(w).Select(b => System.Windows.Automation.AutomationProperties.GetName(b)).ToList();
            foreach (var n in new[] { "Activar Seguro", "Personalizar Seguro", "Activar Hardcore", "Personalizar Hardcore", "Competitivo, Activo", "Extremo, Seleccionado" })
                Assert.True(pnames.Contains(n), n + " not in " + string.Join("|", pnames));
            Assert.All(Descend<System.Windows.Controls.TextBlock>(w).Where(t => t.Text.StartsWith("No hay cambios")), t => Assert.False(t.IsVisible)); // extremo still has pending functions
            // Power page: title, a group header and a setting name (and the AC/DC combo bindings must not error).
            // The pages load off the UI thread and resume through the dispatcher: give this thread its context.
            System.Threading.SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext(System.Windows.Threading.Dispatcher.CurrentDispatcher));
            vm.Navigate.Execute(Page.Power);
            texts = PumpUntil(w, "Suspensión");
            Assert.Contains("Administración de energía", texts);
            Assert.Contains(texts, t => t.StartsWith("Controla el comportamiento energético"));
            Assert.True(texts.Contains("Suspensión"), string.Join("|", texts));
            ((PowerViewModel)vm.CurrentContent).SetTab.Execute("sleep"); // one view per group
            texts = PumpUntil(w, "Tiempo para suspender");
            Assert.Contains("Tiempo para suspender", texts);
            // Drivers page: title, a status count label and a driver name.
            vm.Navigate.Execute(Page.Drivers);
            PumpUntil(w, "Display"); // the group header, once the drivers are read
            foreach (var ex in Descend<System.Windows.Controls.Expander>(w)) ex.IsExpanded = true;
            texts = PumpUntil(w, "AMD Radeon");
            Assert.Contains("Centro de controladores", texts);
            Assert.Contains("En uso", texts);
            Assert.Contains("AMD Radeon", texts);
            Assert.Contains("Buscar actualizaciones", Descend<OpTicX.App.Controls.PendingCard>(w).Select(c => c.Title));
            // Overclock: header, spec from the fake hardware, live value or dash, pending temperature card.
            vm.Navigate.Execute(Page.Overclock);
            foreach (var tab in new[] { "curve", "limit", "cpu", "tune", "live" }) { ((OverclockViewModel)vm.CurrentContent).Tab = tab; Pump(); }
            texts = PumpUntil(w, "Fake CPU 9000");
            Assert.Contains("Control avanzado de hardware", texts);
            Assert.Contains(texts, t => t.StartsWith("Ajusta la gráfica a mano"));
            Assert.Contains(texts, t => t.StartsWith("Fake CPU 9000"));
            Assert.Contains(texts, t => t == "—" || t.EndsWith(" %"));
            Assert.Contains("Temperatura", texts); // live sensor card title (no longer a pending placeholder)
            // Mouse: header, the two parts and the pointer card of the Gaming part.
            vm.Navigate.Execute(Page.Mouse);
            w.UpdateLayout(); Pump();
            texts = new List<string>(); CollectText(w, texts);
            Assert.Contains("Centro de configuración del ratón", texts);
            var mnames = Descend<System.Windows.Controls.Button>(w).Select(x => System.Windows.Automation.AutomationProperties.GetName(x)).ToList();
            foreach (var n in new[] { "Gaming", "Chequeo y mantenimiento", "Aplicar ajustes para jugar" }) Assert.Contains(n, mnames);
            Assert.Contains("Velocidad del puntero", texts);
            // Settings: five sections, revert-all button, admin status and version (revert-all is never invoked).
            vm.Navigate.Execute(Page.Settings);
            w.UpdateLayout(); Pump();
            texts = new List<string>(); CollectText(w, texts);
            foreach (var n in new[] { "Ajustes", "General", "Aplicación", "Seguridad", "Sistema", "Acerca de OpTicX" }) Assert.Contains(n, texts);
            var snames = Descend<System.Windows.Controls.Button>(w).Select(b => System.Windows.Automation.AutomationProperties.GetName(b)).ToList();
            foreach (var n in new[] { "Revertir todo", "Abrir registro", "Español", "English", "Buscar actualizaciones", "Poner este fondo", "Restaurar mi fondo anterior" }) Assert.Contains(n, snames);
            Assert.Contains("Personalización de Windows", texts);
            // The welcome panel from welcome.txt, shown once and the marker gone.
            Assert.Contains("¡Bienvenido a OpTicX!", texts);
            Assert.Contains("Funciones aplicadas: 12 · sin aplicar: 0 · no compatibles: 1 · con error: 0", texts);
            Assert.False(System.IO.File.Exists(System.IO.Path.Combine(dir, "welcome.txt")));
            Assert.Contains(texts, t => t.StartsWith("Sí, se ejecuta") || t.StartsWith("No, faltan"));
            Assert.Contains(texts, t => t == vm.Settings.Version);
            foreach (var n in new[] { "Inicio de la aplicación", "Comportamiento de la ventana", "Aceleración por hardware" }) Assert.Contains(n, texts);
            Assert.Empty(Descend<OpTicX.App.Controls.PendingCard>(w));
            var boxes = Descend<System.Windows.Controls.CheckBox>(w).ToDictionary(b => System.Windows.Automation.AutomationProperties.GetName(b), b => b.IsEnabled);
            Assert.False(boxes["Abrir OpTicX al iniciar sesión"]); // not the installed copy
            foreach (var n in new[] { "Al cerrar, seguir junto al reloj", "Recordar el tamaño y la posición", "Desactivarla en OpTicX" }) Assert.True(boxes[n]);
            // The guide waits for the welcome panel, opens when it closes, and Settings can show it again.
            Assert.Contains("Ver la guía otra vez", snames);
            Assert.False(vm.Guide.IsOpen);
            vm.Welcome.Close.Execute(null);
            Assert.True(vm.Guide.IsOpen);
            w.UpdateLayout(); Pump();
            var gnames = Descend<System.Windows.Controls.Button>(w).Select(b => System.Windows.Automation.AutomationProperties.GetName(b)).ToList();
            foreach (var n in new[] { "Saltar guía", "Atrás", "Siguiente" }) Assert.Contains(n, gnames);
            vm.Guide.Skip.Execute(null);
            Assert.False(vm.Guide.IsOpen);
            Assert.True(System.IO.File.Exists(System.IO.Path.Combine(dir, "guide-seen.txt")));
            // Another look without closing the app: a new window over the same data, same page and size, in the new colours.
            w.Width = 1100; w.Height = 700; w.UpdateLayout(); Pump();
            var neon = Sta.Load("Theme/Theme.xaml"); OpTicX.App.App.UsePalette(neon, () => Sta.Load("Theme/ColorsNeon.xaml"));
            app.Resources.MergedDictionaries[0] = neon;
            var next = new OpTicX.App.MainWindow { DataContext = vm, ShowActivated = false, ShowInTaskbar = false };
            next.Follow(w); next.Show(); w.Retire(); next.UpdateLayout(); Pump();
            Assert.False(w.IsVisible); Assert.True(next.IsVisible);
            Assert.Equal(new[] { 1100.0, 700.0, -20000.0 }, new[] { next.Width, next.Height, next.Left });
            Assert.Equal(Page.Settings, vm.CurrentPage);
            texts = new List<string>(); CollectText(next, texts);
            Assert.Contains("Personalización de Windows", texts);
            var ground = ((System.Windows.Media.SolidColorBrush)neon["Bg.Card"]).Color;
            Assert.Contains(Descend<System.Windows.Controls.Border>(next), b => (b.Background as System.Windows.Media.SolidColorBrush)?.Color == ground);
            vm.Navigate.Execute(Page.Monitor); next.UpdateLayout(); Pump(); // the retired one no longer listens; the new one turns the page
            Assert.IsType<MonitorViewModel>(vm.CurrentContent);
            next.Close();
            Assert.Empty(listener.Msgs);
        }
        finally
        {
            src.Listeners.Remove(listener);
            app.Shutdown();
            System.Windows.Threading.Dispatcher.CurrentDispatcher.InvokeShutdown();
        }
    });

    // The pages read off the UI thread; keep pumping until the expected text is rendered (max ~5 s).
    static List<string> PumpUntil(System.Windows.DependencyObject w, string text)
    {
        var texts = new List<string>();
        for (int i = 0; i < 100; i++)
        {
            (w as System.Windows.UIElement).UpdateLayout(); Pump();
            texts = new List<string>(); CollectText(w, texts);
            if (texts.Any(t => t.StartsWith(text))) return texts;
            System.Threading.Thread.Sleep(50);
        }
        throw new Xunit.Sdk.XunitException("\"" + text + "\" never came: " + string.Join("|", texts));
    }

    static void Pump()
    {
        var f = new System.Windows.Threading.DispatcherFrame();
        System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle, new System.Action(() => f.Continue = false));
        System.Windows.Threading.Dispatcher.PushFrame(f);
    }

    class FakePowerReader : OpTicX.Engine.Power.IPowerSettingsReader
    {
        public IReadOnlyList<OpTicX.Engine.Power.PowerSettingInfo> ReadAll(out IReadOnlyList<string> errors)
        {
            errors = new string[0];
            return new[] { new OpTicX.Engine.Power.PowerSettingInfo { SubgroupGuid = "238c9fa8-0aad-41ed-83f4-97be242c8f20", SettingGuid = "9d7815a6-7ee4-497e-8888-515a05f02364", Name = "Tiempo para suspender", Options = new OpTicX.Engine.Power.PowerOption[0], Ac = 0, Dc = 0, Min = 0, Max = 100, Units = "min" } };
        }
    }

    internal static CliContext FakeCtx(string dir)
    {
        var def = new TweakDefinition
        {
            Id = "t1", Group = "g", Category = "gaming", Risk = "low", Type = "toggle",
            Profiles = new List<string> { "seguro", "competitivo", "extremo", "torneo", "hardcore" }, // valid catalog, so Home really renders
            Name = new LocalizedText { Es = "n", En = "n" }, Does = new LocalizedText { Es = "d", En = "d" }, Tradeoff = new LocalizedText(),
            Changes = new List<ChangeSpec> { new ChangeSpec { Registry = new RegistrySpec { Path = @"HKCU\Software\X", Name = "v", Kind = "dword", Applied = "0", Default = "1" } } }
        };
        var tamper = new TweakDefinition
        {
            Id = "t2", Group = "g", Category = "security", Risk = "low", Type = "toggle", Conditions = new List<string> { "tamper-off" },
            Profiles = def.Profiles, Name = new LocalizedText { Es = "m", En = "m" }, Does = new LocalizedText { Es = "d", En = "d" }, Tradeoff = new LocalizedText(),
            Changes = new List<ChangeSpec> { new ChangeSpec { Registry = new RegistrySpec { Path = @"HKCU\Software\X", Name = "w", Kind = "dword", Applied = "0", Default = "1" } } }
        };
        var fake = new OpTicX.Engine.Tests.Fakes.FakeChange("k", "7", "0", "1");
        var log = new OpTicX.Engine.Engine.ActivityLog(System.IO.Path.Combine(dir, "activity.txt"));
        log.Append(OpTicX.Engine.Engine.ActivityKind.Apply, "act-ok", true); log.Append(OpTicX.Engine.Engine.ActivityKind.Revert, "act-bad", false);
        const string Display = "{4d36e968-e325-11ce-bfc1-08002be10318}", Cl = @"HKLM\SYSTEM\CurrentControlSet\Control\Class\" + Display;
        var reg = new OpTicX.Engine.Tests.Fakes.FakeRegistry();
        reg.Values[OpTicX.Engine.Tests.Fakes.FakeRegistry.K(Cl, "Class")] = "Display";
        reg.Values[OpTicX.Engine.Tests.Fakes.FakeRegistry.K(Cl + @"\0000", "DriverDesc")] = "AMD Radeon";
        reg.Values[OpTicX.Engine.Tests.Fakes.FakeRegistry.K(Cl + @"\0000", "ProviderName")] = "AMD";
        reg.Values[OpTicX.Engine.Tests.Fakes.FakeRegistry.K(Cl + @"\0000", "DriverVersion")] = "2.0.0.0";
        reg.Values[OpTicX.Engine.Tests.Fakes.FakeRegistry.K(Cl + @"\0000", "InfPath")] = "oem2.inf";
        var blob = new byte[40];
        System.Array.Copy(new System.Guid(Display).ToByteArray(), 0, blob, 8, 16);
        System.Array.Copy(System.BitConverter.GetBytes(new System.DateTime(2026, 3, 5, 0, 0, 0, System.DateTimeKind.Utc).ToFileTimeUtc()), 0, blob, 24, 8);
        System.Array.Copy(System.BitConverter.GetBytes((ulong)2 << 48), 0, blob, 32, 8);
        const string Pk = @"HKLM\SYSTEM\DriverDatabase\DriverPackages\amdfendr.inf_amd64_new";
        reg.Values[OpTicX.Engine.Tests.Fakes.FakeRegistry.K(Pk, "")] = "oem2.inf";
        reg.Values[OpTicX.Engine.Tests.Fakes.FakeRegistry.K(Pk, "InfName")] = "amdfendr.inf";
        reg.Values[OpTicX.Engine.Tests.Fakes.FakeRegistry.K(Pk, "Provider")] = "AMD";
        reg.Values[OpTicX.Engine.Tests.Fakes.FakeRegistry.K(Pk, "Version")] = blob;
        return new CliContext
        {
            Hardware = new FakeHw(), OverclockContent = new OpTicX.Engine.Overclock.OverclockContent(),
            PowerSettings = new FakePowerReader(),
            DriverStore = new OpTicX.Engine.Drivers.DriverStoreReader(reg),
            DriverNotes = OpTicX.Engine.Drivers.DriverNotes.From(new OpTicX.Engine.Drivers.DriverNotesData()),
            DriverCleaner = new OpTicX.Engine.Drivers.DriverCleaner(new OpTicX.Engine.Tests.Fakes.FakeCommandRunner(), System.IO.Path.Combine(dir, "backups"), (n, l) => true, null,
                d => 0L, () => 100L << 30, d => { }),
            Activity = log,
            Wallpaper = new OpTicX.Engine.Wallpaper.WallpaperStore(new OpTicX.Engine.Tests.Fakes.FakeRegistry(), new OpTicX.Engine.Tests.FakeDesktopWallpaper(new OpTicX.Engine.Tests.Fakes.FakeRegistry()), System.IO.Path.Combine(dir, "user"), null),
            WallpaperSource = System.IO.Path.Combine(dir, "wallpaper"),
            WelcomeFile = System.IO.Path.Combine(dir, "welcome.txt"),
            ProfileFile = System.IO.Path.Combine(dir, "profile.txt"),
            Catalog = new Catalog { Tweaks = new List<TweakDefinition> { def, tamper } },
            Engine = new TweakEngine(new OpTicX.Engine.Backup.BackupStore(System.IO.Path.Combine(dir, "m.json"), System.IO.Path.Combine(dir, "u.json")),
                t => new OpTicX.Engine.Changes.IChange[] { fake }, t => t.Id != "t2", s => { }, () => false),
        };
    }
}

class FakeHw : OpTicX.Engine.Overclock.IHardwareSource
{
    public OpTicX.Engine.Overclock.HardwareInfo Read() => new OpTicX.Engine.Overclock.HardwareInfo
    {
        TotalRamBytes = 8L << 30,
        Cpu = new OpTicX.Engine.Overclock.CpuInfo { Name = "Fake CPU 9000", Manufacturer = "AuthenticAMD", Cores = 4, Threads = 8 },
        Board = new OpTicX.Engine.Overclock.BoardInfo { Manufacturer = "X", Product = "Y" },
        Ram = new List<OpTicX.Engine.Overclock.RamModule> { new OpTicX.Engine.Overclock.RamModule { CapacityBytes = 8L << 30, SmbiosMemoryType = 26, FormFactor = 8, SpeedMts = 3200, ConfiguredMts = 3200 } },
        Gpus = new List<OpTicX.Engine.Overclock.GpuInfo> { new OpTicX.Engine.Overclock.GpuInfo { Name = "Fake GPU", Vendor = "amd" } },
    };
}
