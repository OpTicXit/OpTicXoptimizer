using OpTicX.Engine.Install;
using System.Threading.Tasks;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Windows.Input;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Engine;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Update;

namespace OpTicX.App.ViewModels
{
    // After Settings: sidebar sections shown as «Próximamente» (SoonViewModel).
    public enum Page { Home, Catalog, Profiles, Power, Drivers, Overclock, Mouse, Settings, Network, Privacy, Services, Debloat, Monitor, Bios, Cleanup, Diagnostics, Log }

    public enum SystemState { Stable, Review, Error }

    public class MainViewModel : ObservableObject
    {
        Page currentPage = Page.Home;
        CatalogViewModel catalog;
        NetworkViewModel network;
        // Replaced by tests and screenshots so they never read the real network.
        public Network.INetworkReader NetworkReader { get; set; } = new Network.WindowsNetworkReader();
        public Network.IPinger Pinger { get; set; } = new Network.WindowsPinger();
        HomeViewModel home;
        ProfilesViewModel profiles;
        PowerViewModel power;
        DriversViewModel drivers;
        OverclockViewModel overclock;
        MouseTestViewModel mouse;
        readonly OperationRunner runner = new OperationRunner();
        readonly Func<string, bool> confirm;
        readonly Func<LiveReadings> liveFactory;
        readonly string userName;
        LiveReadings live;
        MonitorViewModel monitor;
        BiosViewModel bios; // one per app, owned here (Overclock shares it later)

        public MainViewModel(Func<CliContext> loadContext, Localizer localizer, Func<string, bool> confirm = null, Func<LiveReadings> liveFactory = null, string userName = null,
            Func<UpdateChecker> updateChecker = null, Func<AvailableUpdate, string> stageUpdate = null, Action<string> startSelfUpdate = null,
            Func<CliContext, Version, string, ReapplyResult> reapply = null)
        {
            this.confirm = confirm;
            this.reapply = reapply ?? ProfileReapply.Run;
            this.userName = userName ?? Environment.UserName;
            this.liveFactory = liveFactory ?? (() => new LiveReadings(new WindowsCounters(), null, null, new WindowsSensors()));
            Localizer = localizer;
            // Context loads below; the callbacks read it lazily so Settings stays usable when the catalog failed.
            Settings = new SettingsViewModel(localizer, s => Context?.Log?.Invoke(s), IsAdministrator, WindowsBuild(), confirm,
                () => Context == null ? 1 : Cli.Run(new[] { "--revert-all" }, Context, System.IO.TextWriter.Null),
                key => Toast?.Invoke(localizer.Text(key)), () => { catalog?.RefreshAll.Execute(null); power?.Reload.Execute(null); }, runner); // Power caches values read from the system
            var errors = new List<string>();
            try
            {
                Context = loadContext();
                errors.AddRange(CatalogValidator.Validate(Context.Catalog));
                if (Context.Catalog.Tweaks.Count == 0) errors.Add("catalog: no tweaks");
            }
            catch (Exception e) { errors.Add(e.Message); }
            LoadErrors = errors;
            IsLoaded = errors.Count == 0;
            Navigate = new RelayCommand(p => CurrentPage = (Page)p, p => IsLoaded);
            Search = new RelayCommand(_ => { Catalog.Search = SearchText; Catalog.Filter = CatalogFilter.All; CurrentPage = Page.Catalog; }, _ => IsLoaded);
            OpenNotifications = new RelayCommand(_ =>
            {
                if (Updates.HasUpdate && !Catalog.Rows.Any(r => r.Status == RowStatus.Error || r.Status == RowStatus.RevertedByWindows)) { UpdateBannerHidden = false; CurrentPage = Page.Home; return; }
                Catalog.Filter = Catalog.Rows.Any(r => r.Status == RowStatus.Error) ? CatalogFilter.Error : CatalogFilter.RevertedByWindows;
                CurrentPage = Page.Catalog;
            }, _ => IsLoaded);
            OpenSettings = new RelayCommand(_ => CurrentPage = Page.Settings);
            var current = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
            Updates = new UpdateViewModel(
                updateChecker ?? (() => new UpdateChecker(new GitHubUpdateSource(), current, UpdateSignature.EmbeddedPublicKeys(),
                    since => Context?.ReapplyFile != null && ProfileReapply.IsDue(Context.ProfileFile, Context.ReapplyFile, since))),
                stageUpdate ?? (u => new UpdateInstaller(new GitHubUpdateSource(), UpdateInstaller.DefaultUpdatesRoot, UpdateSignature.EmbeddedPublicKeys(), SecureDataDirectory.Ensure).Stage(u)),
                startSelfUpdate ?? (_ => { }), runner, localizer, t => Toast?.Invoke(t), s => Context?.Log?.Invoke(s)) { ProfileText = () => ActiveProfileText };
            // A new check result (startup or "Buscar actualizaciones") shows the banner again after "Ahora no".
            Updates.PropertyChanged += (s, e) => { if (e.PropertyName == nameof(UpdateViewModel.HasUpdate)) { Raise(nameof(NotificationCount)); UpdateBannerHidden = false; } };
            HideUpdateBanner = new RelayCommand(_ => UpdateBannerHidden = true);
            Settings.Updates = Updates;
            if (Context?.Wallpaper != null)
                Settings.Personalization = new PersonalizationViewModel(Context.Wallpaper, Context.WallpaperSource, localizer, t => Toast?.Invoke(t));
            Welcome = WelcomeViewModel.TryLoad(Context?.WelcomeFile, localizer, p => { if (IsLoaded || p == Page.Settings) CurrentPage = p; }, OpenInstallNotes,
                () => { Welcome = null; if (guideAfterWelcome) { guideAfterWelcome = false; Guide.Open(); } }, s => Context?.Log?.Invoke(s));
            // The tour lives next to the welcome marker; it opens once, after the welcome panel when there is one.
            var guideMarker = string.IsNullOrEmpty(Context?.WelcomeFile) ? null : System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Context.WelcomeFile), "guide-seen.txt");
            Guide = new GuideViewModel(guideMarker, localizer, p => { if (IsLoaded || p == Page.Settings) CurrentPage = p; }, s => Context?.Log?.Invoke(s));
            Settings.ReplayGuide = new RelayCommand(_ => Guide.Open());
            RevertAll = Settings.RevertAll;
            localizer.LanguageChanged += (s, e) => RaiseStatus();
            // A broken catalog keeps the first run for later.
            if (IsLoaded && GuideViewModel.ShouldShow(guideMarker)) { if (Welcome == null) Guide.Open(); else guideAfterWelcome = true; }
        }

        bool guideAfterWelcome;
        public GuideViewModel Guide { get; }

        WelcomeViewModel welcome;
        public WelcomeViewModel Welcome { get => welcome; private set => Set(ref welcome, value); }

        void OpenInstallNotes()
        {
            try
            {
                var name = Context?.NotesText?.FileName;
                foreach (var n in new[] { name?.Es, name?.En })
                {
                    var path = n == null || Context.DesktopDir == null ? null : System.IO.Path.Combine(Context.DesktopDir, n);
                    if (path != null && System.IO.File.Exists(path)) { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })?.Dispose(); return; }
                }
                Toast?.Invoke(Localizer.Text("Welcome.NoNotes"));
            }
            catch (Exception e) { Context?.Log?.Invoke("welcome | open notes | " + e.Message); }
        }

        public UpdateViewModel Updates { get; }
        // The banner shows on every page until "Ahora no"; the bell and Ajustes still offer the update.
        public bool ShowUpdateBanner => Updates.HasUpdate && !updateBannerHidden;
        bool updateBannerHidden;
        bool UpdateBannerHidden { get => updateBannerHidden; set { updateBannerHidden = value; Raise(nameof(ShowUpdateBanner)); } }
        public ICommand HideUpdateBanner { get; }

        readonly Func<CliContext, Version, string, ReapplyResult> reapply;

        // Important update: re-applies the saved profile once and restarts Windows. True when a restart was asked for.
        public async Task<bool> RunImportantUpdateAsync()
        {
            if (!IsLoaded || Context.ReapplyFile == null || !ProfileReapply.IsDue(Context.ProfileFile, Context.ReapplyFile, ProfileReapply.RequiredSince)) return false;
            Toast?.Invoke(string.Format(Localizer.Text("Reapply.Running"), ActiveProfileText));
            ReapplyResult res = null;
            var current = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
            var text = Localizer.Text("Reapply.Restart");
            await runner.RunAsync(() => res = reapply(Context, current, text));
            return res != null && res.RestartRequested;
        }

        // Start-up arguments from the self-update hand-off.
        public void OnStartupArgs(string[] args)
        {
            if (Array.IndexOf(args, SelfUpdate.FailedArg) >= 0) { Toast?.Invoke(Localizer.Text("Update.Failed")); return; }
            if (Array.IndexOf(args, SelfUpdate.AfterUpdateArg) < 0) return;
            Toast?.Invoke(string.Format(Localizer.Text("Update.Done"), Version));
            string profile = null;
            try { if (Context?.ProfileFile != null && System.IO.File.Exists(Context.ProfileFile)) profile = System.IO.File.ReadAllText(Context.ProfileFile).Trim(); } catch { }
            // "Actualizar el equipo": the installed profile's review lists what is not applied (new, changed or reverted by Windows).
            if (IsLoaded && CatalogValidator.KnownProfiles.Contains(profile)) OpenReview(profile);
            else Toast?.Invoke(Localizer.Text("Update.NothingForPc"));
        }

        // The window shows this text as a toast.
        public event Action<string> Toast;

        static bool IsAdministrator()
        {
            try { using (var id = System.Security.Principal.WindowsIdentity.GetCurrent()) return new System.Security.Principal.WindowsPrincipal(id).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator); }
            catch { return false; }
        }

        static int WindowsBuild()
        {
            try
            {
                using (var k = Microsoft.Win32.RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.LocalMachine, Microsoft.Win32.RegistryView.Registry64).OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                    return int.TryParse(k?.GetValue("CurrentBuildNumber") as string, out var b) ? b : 0;
            }
            catch { return 0; }
        }

        public CliContext Context { get; }
        public Localizer Localizer { get; }
        public SettingsViewModel Settings { get; }
        public bool IsLoaded { get; }
        public IReadOnlyList<string> LoadErrors { get; }
        public ICommand Navigate { get; }
        public ICommand Search { get; }
        public ICommand OpenNotifications { get; }
        public ICommand OpenSettings { get; }
        public ICommand RevertAll { get; }

        // Status bar and sidebar card.
        public int AppliedCount => !IsLoaded ? 0 : Catalog.Rows.Count(r => r.IsOn);
        public int TotalCount => !IsLoaded ? 0 : Catalog.Rows.Count;
        public string StatusText => AppliedCount == 0 ? Localizer.Text("Bar.None") : string.Format(Localizer.Text("Bar.Applied"), AppliedCount);
        public string AppliedOfText => string.Format(Localizer.Text("Bar.AppliedOf"), AppliedCount, TotalCount);
        public string ActiveProfileText
        {
            get
            {
                try
                {
                    var f = Context?.ProfileFile;
                    var id = f != null && System.IO.File.Exists(f) ? System.IO.File.ReadAllText(f).Trim() : null;
                    return string.IsNullOrEmpty(id) ? "—" : ProfileNames.Label(id, Localizer.Language);
                }
                catch { return "—"; }
            }
        }

        void RaiseStatus() { foreach (var n in new[] { nameof(AppliedCount), nameof(TotalCount), nameof(StatusText), nameof(AppliedOfText), nameof(ActiveProfileText) }) Raise(n); }

        string searchText = "";
        public string SearchText { get => searchText; set => Set(ref searchText, value ?? ""); }

        // Error beats Review beats Stable; read from the shared catalog rows (built on first read, only once loaded).
        public SystemState State => !IsLoaded ? SystemState.Stable
            : Catalog.Rows.Any(r => r.Status == RowStatus.Error) ? SystemState.Error
            : Catalog.Rows.Any(r => r.Status == RowStatus.RevertedByWindows) ? SystemState.Review : SystemState.Stable;
        public int NotificationCount => (Updates?.HasUpdate == true ? 1 : 0) + (!IsLoaded ? 0 : Catalog.Rows.Count(r => r.Status == RowStatus.Error || r.Status == RowStatus.RevertedByWindows));
        public string Version { get; } = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version.ToString(3);

        public Page CurrentPage
        {
            get => currentPage;
            private set { if (Set(ref currentPage, value)) { if (value == Page.Home) home?.Refresh(); RaiseStatus(); Raise(nameof(CurrentContent)); UpdateLive(); } }
        }

        // Catalog, Home and Profiles are built on first visit (they read system state) and share the catalog rows.
        public CatalogViewModel Catalog => catalog ?? (catalog = BuildCatalog());

        void OpenReview(string id)
        {
            CurrentPage = Page.Profiles;
            (CurrentContent as ProfilesViewModel)?.OpenReviewFor(id);
        }

        // Product name and build from the registry (read only); null when unreadable.
        static string WindowsName()
        {
            using (var k = Microsoft.Win32.RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.LocalMachine, Microsoft.Win32.RegistryView.Registry64).OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                return FormatWindowsName(k?.GetValue("ProductName") as string, k?.GetValue("CurrentBuildNumber") as string);
        }

        // The registry ProductName still says "Windows 10" on Windows 11 (build 22000 and later).
        public static string FormatWindowsName(string name, string build)
        {
            if (name == null) return null;
            if (int.TryParse(build, out var b) && b >= 22000) name = name.Replace("Windows 10", "Windows 11");
            return build == null ? name : name + " (" + build + ")";
        }

        // Called by the window when it is minimised / restored.
        // One owner for sampling: it runs while Home, Overclock or the Live monitor is shown and the window is not minimised.
        bool paused;
        public void PauseLive() { paused = true; UpdateLive(); }
        public void ResumeLive() { paused = false; UpdateLive(); }

        // One load test for Power and Overclock. A new result changes what profiles would write, so the catalog is read again.
        AnalysisViewModel analysis;
        AnalysisViewModel Analysis
        {
            get
            {
                if (analysis != null) return analysis;
                analysis = new AnalysisViewModel(Context, Localizer, confirm, liveFactory);
                analysis.Changed += () => Catalog.RefreshAll.Execute(null);
                return analysis;
            }
        }

        void UpdateLive()
        {
            if (paused || (currentPage != Page.Power && currentPage != Page.Overclock)) analysis?.OnHidden();
            var wanted = !paused && (currentPage == Page.Home || currentPage == Page.Overclock || currentPage == Page.Monitor);
            if (wanted)
            {
                var content = CurrentContent; // builds the page's view model so it shares the one LiveReadings
                if (content is HomeViewModel h) h.OnShown();
                else if (content is MonitorViewModel m) m.OnShown();
                else (content as OverclockViewModel)?.OnShown();
            }
            else live?.Stop();
        }

        readonly Dictionary<Page, SoonViewModel> soon = new Dictionary<Page, SoonViewModel>();
        SoonViewModel Soon(Page p) => soon.TryGetValue(p, out var v) ? v : soon[p] = new SoonViewModel(p, Localizer);

        CatalogViewModel BuildCatalog()
        {
            var c = new CatalogViewModel(Context, Localizer, runner, confirm);
            foreach (var r in c.Rows)
                r.PropertyChanged += (s, e) => { if (e.PropertyName == nameof(TweakRowViewModel.Status)) { Raise(nameof(State)); Raise(nameof(NotificationCount)); RaiseStatus(); } };
            return c;
        }

        public object CurrentContent =>
            currentPage == Page.Settings ? Settings
            : SoonViewModel.IsSoon(currentPage) && IsLoaded ? Soon(currentPage)
            : currentPage == Page.Catalog && IsLoaded ? Catalog
            : currentPage == Page.Home && IsLoaded ? home ?? (home = new HomeViewModel(Catalog.Rows, Context.ProfileFile, Localizer, () => Navigate.Execute(Page.Profiles), OpenReview,
                    live ?? (live = liveFactory()), Context.Activity, Context.Hardware, WindowsName, userName)
                    { Tools = new HomeToolsViewModel(Localizer, confirm, s => Context?.Log?.Invoke(s), new OpTicX.Engine.Tools.TempCleaner(OpTicX.Engine.Tools.TempCleaner.DefaultFolders()),
                        new OpTicX.Engine.Tools.WindowsProcessList(), new OpTicX.Engine.Tools.WindowsStartupItems()) })
            : currentPage == Page.Profiles && IsLoaded ? profiles ?? (profiles = new ProfilesViewModel(Catalog.Rows, Context, runner, Localizer, WindowsName))
            : currentPage == Page.Network && IsLoaded ? network ?? (network = new NetworkViewModel(Catalog.Rows, Localizer, NetworkReader, Pinger,
                    Context.Commands, t => Toast?.Invoke(t)))
            : currentPage == Page.Monitor && IsLoaded ? monitor ?? (monitor = new MonitorViewModel(live ?? (live = liveFactory()), () => Context.System?.TotalRamBytes ?? 0, Localizer))
            : currentPage == Page.Bios && IsLoaded ? bios ?? (bios = new BiosViewModel(Context.Firmware, Context.Hardware, Context.OverclockContent, Context.BiosContent, Context.Commands,
                    confirm, () => Navigate.Execute(Page.Overclock), Localizer, t => Toast?.Invoke(t), null))
            : currentPage == Page.Mouse && IsLoaded ? mouse ?? (mouse = new MouseTestViewModel(Localizer, s => Context?.Log?.Invoke(s)))
            : currentPage == Page.Power && IsLoaded && Context.PowerSettings != null ? power ?? (power = new PowerViewModel(Context.PowerSettings, Context.PowerNotes, Context, runner, Localizer, null, Analysis))
            : currentPage == Page.Drivers && IsLoaded && Context.DriverStore != null && Context.DriverNotes != null && Context.DriverCleaner != null
                ? drivers ?? (drivers = new DriversViewModel(Context.DriverStore, Context.DriverNotes, Context.DriverCleaner, runner, Localizer, confirm))
            : currentPage == Page.Overclock && IsLoaded && Context.Hardware != null && Context.OverclockContent != null
                ? overclock ?? (overclock = new OverclockViewModel(Context, runner, Localizer, confirm, PowerStatus.OnBattery,
                    url => Process.Start(url), path => Process.Start(path), () => Navigate.Execute(Page.Power), null, live ?? (live = liveFactory()), Analysis, () => Navigate.Execute(Page.Bios)))
            : null;
    }
}
