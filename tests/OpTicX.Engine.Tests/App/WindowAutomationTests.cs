using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Threading;
using OpTicX.App.ViewModels;
using Xunit;
using Condition = System.Windows.Automation.Condition;

// The real window used from outside, through Windows' own accessibility: the way a screen reader or a voice command does.
// Off the screen and over a made-up PC: the installed app, the mouse and the keyboard are never touched.
[Collection("ApplicationCurrent")]
public class WindowAutomationTests : IClassFixture<WindowAutomationTests.OwnApp>
{
    readonly OwnApp own;
    public WindowAutomationTests(OwnApp own) { this.own = own; }

    [Fact] public void Every_page_opens_from_the_menu_and_all_its_controls_have_a_name() => own.Run(Menu);
    [Fact] public void A_catalog_switch_applies_and_reverts() => own.Run(Switch);
    [Fact] public void Search_details_folded_menu_and_close_button_work() => own.Run(Shell);
    [Fact] public void Grouped_lists_let_a_screen_reader_reach_their_rows() => own.Run(Groups);

    static void Menu()
    {
        Drive(app =>
        {
            var seen = new HashSet<Page>(); var unnamed = new List<string>();
            void Look()
            {
                app.Settle(); var page = app.On(vm => vm.CurrentPage);
                if (!seen.Add(page)) return;
                foreach (var e in app.All(Handled).Where(e => string.IsNullOrWhiteSpace(e.Cached.Name) && !InScrollBar(e)))
                    unnamed.Add(page + ": " + e.Cached.ControlType.ProgrammaticName + " " + e.Cached.AutomationId + " " + e.Cached.ClassName);
            }
            Look();
            foreach (var name in new[] { "Perfiles", "Ajustes", "Inicio" }) { app.Press(app.Button(name)); Look(); } // the rows outside the sections
            foreach (var head in app.All(Kind(ControlType.Button)).Where(e => e.Cached.AutomationId == "Head").Select(e => e.Cached.Name).ToList())
            {
                app.Open(head);
                foreach (var row in app.Rows(head)) { app.Open(head); app.Press(row); Look(); }
            }
            Assert.Equal(new Page[0], Enum.GetValues(typeof(Page)).Cast<Page>().Except(seen).Except(app.On(vm => new[] { vm.HasNvidia ? Page.Home : Page.NvidiaProfiles, vm.HasRadeon ? Page.Home : Page.RadeonProfiles, vm.HasRyzen ? Page.Home : Page.Ryzen, vm.HasIntelApo ? Page.Home : Page.IntelApo }))); // those have a row only on a PC that has the part
            Assert.True(unnamed.Count == 0, unnamed.Count + " without a name: " + string.Join(" ; ", unnamed.Distinct()));
        });
    }

    static void Switch()
    {
        Drive(app =>
        {
            app.Do(vm =>
            {
                // Here what is written stays written, which the made-up PC of the other tests does not do.
                var kept = new Dictionary<string, OpTicX.Engine.Tests.Fakes.FakeChange>(); var dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "opticx-" + System.IO.Path.GetRandomFileName());
                vm.Context.Engine = new OpTicX.Engine.Engine.TweakEngine(new OpTicX.Engine.Backup.BackupStore(System.IO.Path.Combine(dir, "m"), System.IO.Path.Combine(dir, "u")),
                    t => new OpTicX.Engine.Changes.IChange[] { kept.TryGetValue(t.Id, out var c) ? c : kept[t.Id] = new OpTicX.Engine.Tests.Fakes.FakeChange("k:" + t.Id, "0", "1", "0") }, _ => true, _ => { });
                vm.Navigate.Execute(Page.Catalog); foreach (var r in vm.Catalog.Rows) r.Refresh();
            });
            app.Settle();
            TweakRowViewModel Row(MainViewModel vm) => vm.Catalog.Rows.First(r => !r.IsOn && r.Status == RowStatus.NotApplied && r.Risk == "low" && r.HasSwitch && r.Toggle.CanExecute(null));
            var id = app.On(vm => Row(vm).Tweak.Id); var name = app.On(vm => Row(vm).Name);
            app.Do(vm => vm.Catalog.Search = name); app.Settle();
            bool On() => app.On(vm => vm.Catalog.Rows.First(r => r.Tweak.Id == id).IsOn);
            AutomationElement Box() => app.Wait(() => app.All(Kind(ControlType.CheckBox)).FirstOrDefault(e => e.Cached.Name.StartsWith(name)), "the switch of " + name);
            ToggleState Shown() => ((TogglePattern)Box().GetCurrentPattern(TogglePattern.Pattern)).Current.ToggleState;
            Assert.Equal(ToggleState.Off, Shown());
            foreach (var on in new[] { true, false })
            {
                ((TogglePattern)Box().GetCurrentPattern(TogglePattern.Pattern)).Toggle();
                app.Until(() => On() == on && !app.On(vm => vm.IsBusy), "the option " + (on ? "applied" : "reverted"));
                app.Settle(); Assert.Equal(on ? ToggleState.On : ToggleState.Off, Shown()); // what it shows is what it did
            }
        });
    }

    static void Shell()
    {
        Drive(app =>
        {
            var box = app.One("SearchBox"); ((ValuePattern)box.GetCurrentPattern(ValuePattern.Pattern)).SetValue("edge"); app.Settle();
            Assert.Equal("edge", app.On(vm => vm.SearchText));
            app.Do(vm => vm.Search.Execute(null)); app.Settle(); Assert.Equal(Page.Catalog, app.On(vm => vm.CurrentPage));

            Assert.Empty(app.All(Id("DetailsClose")));
            var name = app.On(vm => vm.Catalog.View.Cast<TweakRowViewModel>().First().Name);
            app.Press(app.Wait(() => app.All(Id("Open")).FirstOrDefault(e => e.Cached.Name.Contains(name)), "the row of " + name)); app.Settle();
            Assert.Equal(name, app.On(vm => vm.Details?.Name));
            app.Press(app.One("DetailsClose")); app.Settle(); Assert.Null(app.On(vm => vm.Details)); Assert.Empty(app.All(Id("DetailsClose")));

            // Folded, the menu shows icons only: the names still have to be there for whoever cannot see them.
            var before = app.All(Kind(ControlType.Button)).Select(e => e.Cached.Name).Where(n => n.Length > 0).ToList();
            app.Press(app.One("CollapseToggle")); app.Settle();
            Assert.Contains("Inicio", before); Assert.Contains("Inicio", app.All(Kind(ControlType.Button)).Select(e => e.Cached.Name));
            app.Press(app.One("CollapseToggle")); app.Settle();

            app.Press(app.All(Kind(ControlType.Button)).Last(e => e.Cached.Name == "Cerrar"));
            app.Until(() => app.Closed, "the window closed");
        });
    }

    static void Groups()
    {
        Drive(app =>
        {
            // Before applying a profile: the group says its name in the user's language and holds what is about to change.
            app.Do(vm => vm.OpenReview("seguro")); app.Settle();
            var first = app.On(vm => ((ProfilesViewModel)vm.CurrentContent).Review.Items.Cast<ReviewItemViewModel>().First().Row); var title = app.Ui.Invoke(() => (string)Application.Current.FindResource("Cat.Name." + first.Category));
            Expand(app, title); app.Wait(() => app.All(Kind(ControlType.CheckBox)).FirstOrDefault(e => e.Cached.Name.Contains(first.Name)), "the change " + first.Name);

            app.Do(vm => vm.Navigate.Execute(Page.Drivers)); app.Settle();
            Expand(app, "Display"); app.Wait(() => app.All(Seen).FirstOrDefault(e => e.Cached.Name.Contains("AMD Radeon")), "the driver");
        });
    }
    static void Expand(App app, string group)
    {
        var g = app.Wait(() => app.All(Kind(ControlType.Group)).FirstOrDefault(e => e.Cached.Name == group), "the group " + group);
        ((ExpandCollapsePattern)g.GetCurrentPattern(ExpandCollapsePattern.Pattern)).Expand(); app.Settle();
    }

    // ---- What the steps are written with.
    static Condition Kind(ControlType t) => new PropertyCondition(AutomationElement.ControlTypeProperty, t);
    static Condition Id(string id) => new PropertyCondition(AutomationElement.AutomationIdProperty, id);
    static readonly Condition Handled = new OrCondition(new[] { ControlType.Button, ControlType.CheckBox, ControlType.ComboBox, ControlType.Edit, ControlType.RadioButton, ControlType.Slider, ControlType.TabItem, ControlType.Hyperlink }.Select(t => (Condition)Kind(t)).ToArray());
    static readonly Condition Seen = new PropertyCondition(AutomationElement.IsControlElementProperty, true); // WPF leaves hidden ones out of it
    static bool InScrollBar(AutomationElement e)
    {
        for (var p = TreeWalker.RawViewWalker.GetParent(e); p != null; p = TreeWalker.RawViewWalker.GetParent(p))
            if (p.Current.ControlType == ControlType.ScrollBar || p.Current.ControlType == ControlType.Slider || p.Current.ControlType == ControlType.ComboBox) return true;
            else if (p.Current.ControlType == ControlType.Window) return false;
        return false;
    }

    class App
    {
        public AutomationElement Window; public Dispatcher Ui; public MainViewModel Vm; public volatile bool Closed;

        public T On<T>(Func<MainViewModel, T> read) => Ui.Invoke(() => read(Vm));
        public void Do(Action<MainViewModel> act) => Ui.Invoke(() => act(Vm));
        /// <summary>Until the window has nothing left to do: the pages load off its thread and come back to it.</summary>
        public void Settle()
        {
            for (var i = 0; i < 3; i++) { Ui.Invoke(() => { }, DispatcherPriority.ApplicationIdle); Until(() => !On(vm => vm.IsBusy), "it stopped working"); }
        }
        public void Until(Func<bool> ok, string what) => Wait(() => ok() ? "" : null, what);
        public T Wait<T>(Func<T> find, string what) where T : class
        {
            for (var end = DateTime.UtcNow.AddSeconds(15); ;)
            {
                var x = find(); if (x != null) return x;
                if (DateTime.UtcNow > end) throw new Xunit.Sdk.XunitException("Never happened: " + what);
                Thread.Sleep(30);
            }
        }
        public List<AutomationElement> All(Condition which, AutomationElement under = null)
        {
            var c = new CacheRequest(); foreach (var p in new[] { AutomationElement.NameProperty, AutomationElement.AutomationIdProperty, AutomationElement.ControlTypeProperty, AutomationElement.ClassNameProperty }) c.Add(p);
            using (c.Activate()) return (under ?? Window).FindAll(TreeScope.Descendants, new AndCondition(Seen, which)).Cast<AutomationElement>().ToList();
        }
        public AutomationElement One(string id) => Wait(() => All(Id(id)).FirstOrDefault(), id);
        public void Press(AutomationElement e) => ((InvokePattern)e.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        public AutomationElement Button(string name) => Wait(() => All(Kind(ControlType.Button)).FirstOrDefault(e => e.Cached.Name == name), name);
        AutomationElement Head(string section) => Wait(() => All(Kind(ControlType.Button)).FirstOrDefault(e => e.Cached.AutomationId == "Head" && e.Cached.Name == section), section);
        public void Open(string section)
        {
            var t = (TogglePattern)Head(section).GetCurrentPattern(TogglePattern.Pattern);
            if (t.Current.ToggleState != ToggleState.On) { t.Toggle(); Settle(); }
        }
        /// <summary>The pages of an open section: the buttons between its heading and the next one.</summary>
        public List<AutomationElement> Rows(string section) =>
            All(Kind(ControlType.Button)).SkipWhile(e => e.Cached.AutomationId != "Head" || e.Cached.Name != section).Skip(1).TakeWhile(e => e.Cached.AutomationId != "Head" && e.Cached.ClassName == "Button" && e.Cached.AutomationId == "").ToList();
    }

    // Every test gets a new window with its own made-up PC.
    static void Drive(Action<App> steps)
    {
        var app = new App { Ui = Application.Current.Dispatcher }; Window w = null;
        app.Window = AutomationElement.FromHandle(app.Ui.Invoke(() =>
        {
            w = ScreenshotRender.FakeWindow(Application.Current); app.Vm = (MainViewModel)w.DataContext;
            w.Closed += (s, e) => app.Closed = true;
            w.Show(); if (app.Vm.Guide.IsOpen) app.Vm.Guide.Skip.Execute(null);
            return new System.Windows.Interop.WindowInteropHelper(w).Handle;
        }));
        try { app.Settle(); steps(app); Assert.True(failed == null, failed); }
        finally { failed = null; if (!app.Closed) app.Ui.Invoke(w.Close); }
    }
    static string failed; // on the window's own thread

    /// <summary>WPF allows one Application for each domain and MainWindowSmokeTests already has this one's, so these windows live in another.</summary>
    public sealed class OwnApp : IDisposable
    {
        readonly AppDomain domain = AppDomain.CreateDomain("window", null, AppDomain.CurrentDomain.SetupInformation);
        public OwnApp() => domain.DoCallBack(Start);
        public void Dispose() => domain.DoCallBack(Stop);

        public void Run(CrossAppDomainDelegate test)
        {
            domain.SetData("error", null); domain.SetData("test", test); domain.DoCallBack(Guarded);
            var error = (string)domain.GetData("error"); Assert.True(error == null, error);
        }
        static void Guarded()
        {
            try { ((CrossAppDomainDelegate)AppDomain.CurrentDomain.GetData("test"))(); }
            catch (Exception e) { AppDomain.CurrentDomain.SetData("error", e.ToString()); } // as text: not every exception can cross
        }

        static Thread ui;
        static void Start()
        {
            var ready = new ManualResetEventSlim();
            ui = new Thread(() =>
            {
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
                var a = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                foreach (var r in new[] { "Theme/Theme.xaml", "Theme/Brand.xaml", "Strings/Strings.es.xaml" }) a.Resources.MergedDictionaries.Add(Sta.Load(r));
                a.DispatcherUnhandledException += (s, e) => { failed = failed ?? e.Exception.ToString(); e.Handled = true; };
                a.Startup += (s, e) => ready.Set();
                a.Run();
            }) { IsBackground = true };
            ui.SetApartmentState(ApartmentState.STA); ui.Start();
            Assert.True(ready.Wait(60000), "the app did not start");
        }
        static void Stop() { Application.Current.Dispatcher.Invoke(Application.Current.Shutdown); ui.Join(10000); }
    }
}
