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

    static TweakDefinition Valid() => new TweakDefinition
    {
        Id = "t1", Group = "g", Category = "gaming", Risk = "low", Type = "toggle",
        Profiles = new List<string> { "seguro", "competitivo", "extremo", "torneo", "hardcore" },
        Name = new LocalizedText { Es = "n", En = "n" },
        Does = new LocalizedText { Es = "d", En = "d" },
        Tradeoff = new LocalizedText(),
        Changes = new List<ChangeSpec> { new ChangeSpec { Registry = new RegistrySpec { Path = @"HKCU\Software\X", Name = "v", Kind = "dword", Applied = "0", Default = "1" } } }
    };

    static CliContext Ctx(TweakDefinition t) => new CliContext { Catalog = new Catalog { Tweaks = new List<TweakDefinition> { t } } };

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
        Assert.NotEmpty(vm.LoadErrors);
    }

    [Fact]
    public void Main_EmptyCatalog_NotLoaded()
    {
        var vm = new MainViewModel(() => new CliContext { Catalog = new Catalog() }, Loc());
        Assert.False(vm.IsLoaded);
        Assert.NotEmpty(vm.LoadErrors);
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
        var app = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
        try
        {
            app.Resources.MergedDictionaries.Add(Sta.Load("Theme/Theme.xaml"));
            app.Resources.MergedDictionaries.Add(Sta.Load("Strings/Strings.es.xaml"));
            var dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "opticx-" + System.IO.Path.GetRandomFileName());
            var loc = new Localizer(System.IO.Path.Combine(dir, "language.txt"), new System.Globalization.CultureInfo("es-ES"));
            loc.Resource = k => app.TryFindResource(k) as string; // as App.xaml wires it
            var vm = new MainViewModel(() => FakeCtx(dir), loc,
                liveFactory: () => new OpTicX.Engine.SystemAccess.LiveReadings(new OpTicX.Engine.Tests.Fakes.FakeCounters(), () => new List<OpTicX.Engine.SystemAccess.DriveUsage> { new OpTicX.Engine.SystemAccess.DriveUsage { Name = "C:\\", TotalBytes = 100L << 30, FreeBytes = 40L << 30 } }, (_, a) => new System.IO.MemoryStream()));
            var w = new OpTicX.App.MainWindow { DataContext = vm, ShowActivated = false, ShowInTaskbar = false, WindowStartupLocation = System.Windows.WindowStartupLocation.Manual, Left = -20000, Top = 0 };
            w.Show(); w.UpdateLayout();
            Pump();
            var buttons = Descend<System.Windows.Controls.Button>(w).ToList();
            var nav = buttons.Where(b => b.CommandParameter is Page).ToList();
            Assert.Equal(8 + 6, nav.Count); // sidebar + the six tool buttons on Home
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
            // Catalog page: rendered title, row name, status/risk tags and every filter pill.
            vm.Navigate.Execute(Page.Catalog);
            w.UpdateLayout(); Pump();
            texts = new List<string>(); CollectText(w, texts);
            Assert.Contains("Centro de optimización", texts);
            Assert.Contains(texts, t => t.StartsWith("Explora, administra y aplica"));
            Assert.Contains("n", texts);            // tweak name from the fake catalog
            Assert.Contains(texts, t => t.StartsWith("Se omite"));  // tamper-off row: visible reason
            Assert.Contains("No aplicada", texts);  // status tag
            Assert.Contains("Riesgo bajo", texts);  // risk badge
            var names = Descend<System.Windows.Controls.Button>(w).Select(b => System.Windows.Automation.AutomationProperties.GetName(b)).ToList();
            foreach (var n in new[] { "Todas", "Aplicadas", "No aplicadas", "Riesgo alto", "Revertidas por Windows", "Error", "Gaming", "Seguridad" })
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
            w.Close();
            Assert.Empty(listener.Msgs);
        }
        finally
        {
            src.Listeners.Remove(listener);
            app.Shutdown();
            System.Windows.Threading.Dispatcher.CurrentDispatcher.InvokeShutdown();
        }
    });

    static void Pump()
    {
        var f = new System.Windows.Threading.DispatcherFrame();
        System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle, new System.Action(() => f.Continue = false));
        System.Windows.Threading.Dispatcher.PushFrame(f);
    }

    static CliContext FakeCtx(string dir)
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
        return new CliContext
        {
            Activity = log,
            ProfileFile = System.IO.Path.Combine(dir, "profile.txt"),
            Catalog = new Catalog { Tweaks = new List<TweakDefinition> { def, tamper } },
            Engine = new TweakEngine(new OpTicX.Engine.Backup.BackupStore(System.IO.Path.Combine(dir, "m.json"), System.IO.Path.Combine(dir, "u.json")),
                t => new OpTicX.Engine.Changes.IChange[] { fake }, t => t.Id != "t2", s => { }, () => false),
        };
    }
}
