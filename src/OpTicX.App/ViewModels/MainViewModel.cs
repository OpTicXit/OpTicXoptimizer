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
using OpTicX.Engine.Overclock;
using OpTicX.Engine.Update;

namespace OpTicX.App.ViewModels
{
    public enum Page { Home, Catalog, Profiles, Power, Drivers, Overclock, Mouse, Settings, Network, Privacy, Services, Debloat, Monitor, Bios, Cleanup, Diagnostics, Log, Programs, Repairs, GameGpu, Interrupts, Fps, Streaming, Latency, Graphics, UsbRate, Disks, Featured, Info, IntelApo, NvidiaProfiles, RadeonProfiles, Ryzen, GameLatency, GpuTuning, Defender }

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
            Func<CliContext, Version, string, ReapplyResult> reapply = null, IReadOnlyDictionary<string, TweakReading> readings = null, bool readingLater = false)
        {
            this.readings = readings; this.readingLater = readingLater;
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
            if (IsLoaded) EndLive(); // left over from a crash or a power cut
            if (IsLoaded && Context.Brake != null && HasNvidia && Context.System.IsLaptop) StartBrakeWatch();
            if (IsLoaded && Context.GpuFan != null) fanTimer = new System.Threading.Timer(_ => { try { Context.GpuFan.Tick(); } catch (Exception e) { Context.Log?.Invoke("error | fan curve | " + e.Message); } }, null, 5000, 3000);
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
                Settings.Personalization = new PersonalizationViewModel(Context.Wallpaper, Context.WallpaperSource, localizer, t => Toast?.Invoke(t)) { Menu = Context.Registry == null ? null : new OpTicX.Engine.Tools.DesktopMenu(Context.Registry, System.Reflection.Assembly.GetExecutingAssembly().Location) };
            Welcome = WelcomeViewModel.TryLoad(Context?.WelcomeFile, localizer, p => { if (IsLoaded || p == Page.Settings) CurrentPage = p; }, OpenInstallNotes,
                () => { Welcome = null; if (guideAfterWelcome) { guideAfterWelcome = false; Guide.Open(); } }, s => Context?.Log?.Invoke(s));
            // The tour lives next to the welcome marker; it opens once, after the welcome panel when there is one.
            var guideMarker = string.IsNullOrEmpty(Context?.WelcomeFile) ? null : System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Context.WelcomeFile), "guide-seen.txt");
            Guide = new GuideViewModel(guideMarker, localizer, p => { if (IsLoaded || p == Page.Settings) CurrentPage = p; }, s => Context?.Log?.Invoke(s));
            userDir = guideMarker == null ? null : System.IO.Path.GetDirectoryName(guideMarker);
            LoadSeen();
            News = new NewsViewModel(userDir == null ? null : System.IO.Path.Combine(userDir, "news-seen.txt"), Version, Welcome != null || GuideViewModel.ShouldShow(guideMarker), localizer, OpenUrl, s => Context?.Log?.Invoke(s));
            Settings.ReplayGuide = new RelayCommand(_ => Guide.Open());
            Settings.OpenGraphics = new RelayCommand(_ => Navigate.Execute(Page.Graphics));
            RevertAll = Settings.RevertAll;
            localizer.LanguageChanged += (s, e) => RaiseStatus();
            // A broken catalog keeps the first run for later.
            if (IsLoaded && GuideViewModel.ShouldShow(guideMarker)) { if (Welcome == null) Guide.Open(); else guideAfterWelcome = true; }
        }

        readonly IReadOnlyDictionary<string, TweakReading> readings; // read before the window opened
        bool readingLater; // the rows are made without a state; ShowReadings brings it before the window is seen

        /// <summary>The states read meanwhile. Null = that failed: each row reads its own.</summary>
        public void ShowReadings(IReadOnlyDictionary<string, TweakReading> read)
        {
            readingLater = false;
            if (!IsLoaded || catalog == null) return;
            foreach (var r in catalog.Rows) if (read != null && read.TryGetValue(r.Tweak.Id ?? "", out var x)) r.Show(x); else r.Refresh();
            home?.Refresh(); RaiseStatus();
        }
        /// <summary>Says how many options were put back when the app started. Nothing to say, no notice.</summary>
        public void TellKept(OpTicX.Engine.Install.KeepResult r)
        {
            var n = r == null ? 0 : r.Back.Count + (r.Driver > 0 ? 1 : 0);
            if (n > 0) Toast?.Invoke(string.Format(Localizer.Text(n == 1 ? "Keep.One" : "Keep.Many"), n));
        }

        public bool IsBusy => runner.IsBusy;
        /// <summary>Before the app closes: waits for what is running, so no change is left half made.</summary>
        public System.Threading.Tasks.Task FinishAsync() { runner.Close(); return runner.IdleAsync(); }
        bool guideAfterWelcome;
        readonly string userDir;
        public NewsViewModel News { get; }

        static void OpenUrl(string url) { try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose(); } catch (Exception) { } }

        // Asks where to save a report; null = cancelled. Replaced by tests.
        public Func<string, string> SavePath { get; set; } = name =>
        {
            var d = new Microsoft.Win32.SaveFileDialog { FileName = name, DefaultExt = ".txt", Filter = "TXT|*.txt" };
            return d.ShowDialog() == true ? d.FileName : null;
        };

        // Asks for a game's .exe; null = cancelled. Replaced by tests.
        public Func<string> PickGame { get; set; } = () =>
        {
            var d = new Microsoft.Win32.OpenFileDialog { Filter = "EXE|*.exe" };
            return d.ShowDialog() == true ? d.FileName : null;
        };

        // Asks for the USB driver's zip; null = cancelled. Replaced by tests.
        public Func<string> PickZip { get; set; } = () =>
        {
            var d = new Microsoft.Win32.OpenFileDialog { Filter = "ZIP|*.zip" };
            return d.ShowDialog() == true ? d.FileName : null;
        };

        // ---- sidebar badges: "4/12" on pages made of options, «Nuevo» on new pages until they are opened once.
        static readonly Page[] NewPages = { Page.Privacy, Page.Services, Page.Debloat, Page.Programs, Page.Cleanup, Page.Repairs, Page.Diagnostics, Page.Log, Page.GameGpu, Page.Interrupts, Page.Fps, Page.Streaming, Page.Latency, Page.Graphics, Page.UsbRate, Page.Disks, Page.Featured, Page.Info, Page.IntelApo, Page.NvidiaProfiles, Page.RadeonProfiles, Page.Ryzen, Page.GameLatency, Page.GpuTuning, Page.Defender };
        readonly HashSet<Page> seen = new HashSet<Page>();
        string SeenFile => userDir == null ? null : System.IO.Path.Combine(userDir, "pages-seen.txt");
        void LoadSeen()
        {
            try { if (SeenFile != null && System.IO.File.Exists(SeenFile)) foreach (var l in System.IO.File.ReadAllLines(SeenFile)) if (Enum.TryParse(l, out Page p)) seen.Add(p); }
            catch (Exception) { }
        }

        void MarkSeen(Page p)
        {
            if (!NewPages.Contains(p) || !seen.Add(p)) return;
            try { if (SeenFile != null) { System.IO.Directory.CreateDirectory(userDir); System.IO.File.WriteAllLines(SeenFile, seen.Select(x => x.ToString())); } }
            catch (Exception e) { Context?.Log?.Invoke("pages | " + e.Message); }
        }

        public IReadOnlyDictionary<Page, string> Badges
        {
            get
            {
                var d = new Dictionary<Page, string>();
                if (!IsLoaded) return d;
                foreach (var p in NewPages) if (!seen.Contains(p)) d[p] = Localizer.Text("Nav.New");
                void Count(Page p, IEnumerable<TweakRowViewModel> rows) { var l = rows.Where(r => r.Counts).ToList(); if (!d.ContainsKey(p) && l.Count > 0) d[p] = l.Count(r => r.IsOn) + "/" + l.Count; }
                Count(Page.Catalog, Catalog.Rows);
                Count(Page.Privacy, Catalog.Rows.Where(r => CatalogSliceViewModel.Belongs(Page.Privacy, r)));
                Count(Page.Graphics, Catalog.Rows.Where(r => CatalogSliceViewModel.Belongs(Page.Graphics, r) && r.Status != RowStatus.NotCompatible));
                Count(Page.Disks, Catalog.Rows.Where(r => CatalogSliceViewModel.Belongs(Page.Disks, r) && r.Status != RowStatus.NotCompatible));
                Count(Page.Featured, Catalog.Rows.Where(r => CatalogSliceViewModel.Belongs(Page.Featured, r) && r.Status != RowStatus.NotCompatible));
                Count(Page.Debloat, Catalog.Rows.Where(r => CatalogSliceViewModel.Belongs(Page.Debloat, r)));
                return d;
            }
        }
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
            if (!IsLoaded) return false;
            ReapplyResult res = null;
            var current = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
            var text = Localizer.Text("Reapply.Restart");
            if (Context.ReapplyFile != null && ProfileReapply.IsDue(Context.ProfileFile, Context.ReapplyFile, ProfileReapply.RequiredSince))
            {
                Toast?.Invoke(string.Format(Localizer.Text("Reapply.Running"), ActiveProfileText));
                await runner.RunAsync(() => res = reapply(Context, current, text));
                return res != null && res.RestartRequested;
            }
            // An update that adds settings to the user's profile applies them and restarts Windows.
            var profile = SavedProfile();
            if (Context.ProfileSeenFile == null || !CatalogValidator.KnownProfiles.Contains(profile)) return false;
            var added = ProfileSeen.Added(Context.ProfileSeenFile, Context.Catalog, profile);
            if (added == null || added.Count == 0) return false;
            // Noted first: if this fails, never restart (it would come back on every start).
            try { ProfileSeen.Save(Context.ProfileSeenFile, Context.Catalog, Context.EnsureDataDir); }
            catch (Exception e) { Context.Log?.Invoke("error | profile-seen | " + e.Message); return false; }
            Toast?.Invoke(string.Format(Localizer.Text("Reapply.Added"), ActiveProfileText, added.Count));
            await runner.RunAsync(() => res = ApplyAdded(Context, added, profile, current, text));
            return res != null && res.RestartRequested;
        }

        /// <summary>First start after the restart of a profile: checks that Windows kept every setting and shows it. True when there was something to check.</summary>
        public async Task<bool> ConfirmProfileAsync(Func<CliContext, bool> due = null)
        {
            if (!IsLoaded || !(due ?? (c => ProfileCheck.IsDue(c)))(Context)) return false;
            ProfileConfirmation r = null;
            await runner.RunWhenIdleAsync(() => r = ProfileCheck.Run(Context));
            if (r == null || r.Total == 0) return true;
            var touched = new HashSet<string>(r.Fixed.Concat(r.Failed));
            foreach (var row in Catalog.Rows.Where(x => touched.Contains(x.Tweak.Id))) row.Refresh();
            CurrentPage = Page.Profiles;
            (CurrentContent as ProfilesViewModel)?.ShowConfirmation(r);
            RaiseStatus();
            return true;
        }

        // Replaced by tests.
        public Func<CliContext, IReadOnlyList<string>, string, Version, string, ReapplyResult> ApplyAdded { get; set; } = (c, a, p, v, t) => ProfileReapply.ApplyAdded(c, a, p, v, t);

        string SavedProfile()
        {
            try { if (Context.ProfileFile != null && System.IO.File.Exists(Context.ProfileFile)) return System.IO.File.ReadAllText(Context.ProfileFile).Trim(); } catch { }
            return null;
        }

        // Shows one catalog item: its name in the search box.
        void OpenCatalogItem(string id)
        {
            var row = Catalog?.Rows.FirstOrDefault(r => r.Tweak.Id == id);
            if (row == null) return;
            Catalog.Search = row.Name; Catalog.Filter = CatalogFilter.All; CurrentPage = Page.Catalog;
        }

        // Start-up arguments from the self-update hand-off.
        public void OnStartupArgs(string[] args)
        {
            var changed = ProfileChanged();
            if (Array.IndexOf(args, SelfUpdate.FailedArg) >= 0) { Toast?.Invoke(Localizer.Text("Update.Failed")); return; }
            if (Array.IndexOf(args, SelfUpdate.AfterUpdateArg) < 0) return;
            // Only a release that changes the user's own profile takes them to its review, and only if something is left to do.
            var review = changed != null && !OpTicX.App.Profiles.ProfileMath.Plan(Catalog.Rows, Context, changed).IsEmpty;
            Toast?.Invoke(string.Format(Localizer.Text(review ? "Update.ProfileChanged" : "Update.Done"), Version));
            if (review) OpenReview(changed);
        }

        // The active profile when this version gives it other settings than the last one that ran here; null if not. Notes this version for next time.
        string ProfileChanged()
        {
            if (!IsLoaded || Context.ProfileSeenFile == null) return null;
            var profile = SavedProfile();
            var changed = CatalogValidator.KnownProfiles.Contains(profile) && ProfileSeen.Changed(Context.ProfileSeenFile, Context.Catalog, profile);
            try { ProfileSeen.Save(Context.ProfileSeenFile, Context.Catalog, Context.EnsureDataDir); }
            catch (Exception e) { Context.Log?.Invoke("error | profile-seen | " + e.Message); }
            return changed ? profile : null;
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

        // The laptop holding the card back is noticed while the app is open, also in the tray: that is where it is during a game.
        System.Threading.Timer brakeTimer;
        /// <summary>Title and text of a notice for whoever is not looking at the window.</summary>
        public event Action<string, string> Notice;

        void StartBrakeWatch()
        {
            var ui = System.Threading.SynchronizationContext.Current;
            void Keep(OpTicX.Engine.SystemAccess.BrakeEpisode e)
            {
                try { OpTicX.Engine.SystemAccess.SecureDataDirectory.Ensure(System.IO.Path.GetDirectoryName(Context.BrakeFile)); OpTicX.Engine.SystemAccess.BrakeFile.Write(Context.BrakeFile, e); }
                catch (Exception x) { Context.Log?.Invoke("error | gpu brake | " + x.Message); }
            }
            Context.Brake.Grew += Keep;
            Context.Brake.Braked += e =>
            {
                Keep(e); Context.Log?.Invoke("gpu brake | the computer held the card back | " + e.Write());
                void Tell() => Notice?.Invoke(Localizer.Text("Brake.Title"), Localizer.Text("Brake.Notice"));
                if (ui != null) ui.Post(_ => Tell(), null); else Tell();
            };
            brakeTimer = new System.Threading.Timer(_ => { try { Context.Brake.Tick(); } catch (Exception x) { Context.Log?.Invoke("error | gpu brake | " + x.Message); } }, null, 10000, OpTicX.Engine.SystemAccess.BrakeWatch.PeriodSeconds * 1000);
        }

        /// <summary>The notice, inside the window.</summary>
        public void Say(string text) => Toast?.Invoke(text);
        public void ShowPower() { if (IsLoaded) CurrentPage = Page.Power; }

        /// <summary>When, how long and how hot, alike in every language.</summary>
        public static string Describe(OpTicX.Engine.SystemAccess.BrakeEpisode e) => string.Join(" · ", new[]
        {
            e.At.ToString("g"), Math.Round(e.Seconds) + " s", e.CpuC == null ? null : "CPU " + Math.Round(e.CpuC.Value) + " °C", e.GpuC == null ? null : "GPU " + Math.Round(e.GpuC.Value) + " °C",
        }.Where(x => x != null));

        // The user's fan curve is followed while the app is open, also in the tray.
        System.Threading.Timer fanTimer;
        /// <summary>Live mode lasts as long as the app is open: nobody would watch for OBS closing afterwards.</summary>
        public void EndLive()
        {
            overclock?.EndDisplayTest();
            brakeTimer?.Dispose(); brakeTimer = null;
            if (fanTimer != null) { fanTimer.Dispose(); fanTimer = null; try { Context.GpuFan.Pause(); } catch (Exception e) { Context.Log?.Invoke("error | fan curve | " + e.Message); } }
            if (runner.IsBusy) return; // the next start puts it back
            try { Context?.Live?.End(); } catch (Exception e) { Context.Log?.Invoke("error | live | " + e.Message); }
        }

        public CliContext Context { get; }
        public Localizer Localizer { get; }
        public SettingsViewModel Settings { get; }
        public bool IsLoaded { get; }
        public bool HasNvidia => IsLoaded && Context.System?.GpuVendors?.Contains("nvidia") == true;
        /// <summary>Where the .nip files are saved. Replaced by tests.</summary>
        public string NipFolder { get; set; } = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "OpTicX NVIDIA");
        /// <summary>The Intel APO page is only offered to processors that can use it.</summary>
        public bool HasIntelApo => IsLoaded && IntelApoViewModel.Offers(Context);
        public bool HasRadeon => IsLoaded && Context.System?.GpuVendors?.Contains("amd") == true;
        public bool HasRyzen => IsLoaded && RyzenViewModel.Offers(Context);
        public IReadOnlyList<string> LoadErrors { get; }
        public ICommand Navigate { get; }
        public ICommand Search { get; }
        public ICommand OpenNotifications { get; }
        public ICommand OpenSettings { get; }
        public ICommand RevertAll { get; }

        // Status bar and sidebar card.
        public int AppliedCount => !IsLoaded ? 0 : Catalog.Rows.Count(r => r.Counts && r.IsOn);
        public int TotalCount => !IsLoaded ? 0 : Catalog.Rows.Count(r => r.Counts);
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
                    return string.IsNullOrEmpty(id) ? "—" : ProfileNames.Label(id, Localizer);
                }
                catch { return "—"; }
            }
        }

        void RaiseStatus() { foreach (var n in new[] { nameof(AppliedCount), nameof(TotalCount), nameof(StatusText), nameof(AppliedOfText), nameof(ActiveProfileText), nameof(Badges) }) Raise(n); }

        // ---- the open page's own guide: what it is for, how to use it, how to tell good from bad, and what to watch out for.
        bool showHelp;
        public bool ShowHelp { get => showHelp; set => Set(ref showHelp, value); }
        ICommand toggleHelp;
        public ICommand ToggleHelp => toggleHelp ?? (toggleHelp = new RelayCommand(_ => ShowHelp = !ShowHelp));
        TweakRowViewModel details;
        /// <summary>The option whose details are open at the side, or null.</summary>
        public TweakRowViewModel Details { get => details; private set => Set(ref details, value); }
        ICommand showDetails, closeDetails;
        public ICommand ShowDetails => showDetails ?? (showDetails = new RelayCommand(r => Details = r as TweakRowViewModel));
        public ICommand CloseDetails => closeDetails ?? (closeDetails = new RelayCommand(_ => Details = null));
        public string HelpTitle => Localizer.Text("Nav." + currentPage);
        static readonly string[] HelpGlyphs = { "\uE946", "\uE8FD", "\uE9D9", "\uE7BA" };
        public IReadOnlyList<NewsItem> HelpSections => Localizer.Text("Help." + currentPage).Split('|').Take(HelpGlyphs.Length)
            .Select((x, i) => new NewsItem { Icon = HelpGlyphs[i], Title = Localizer.Text("Help.Part." + i), Text = x.Trim() }).ToList();

        string searchText = "";
        public string SearchText { get => searchText; set => Set(ref searchText, value ?? ""); }

        // Error beats Review beats Stable; read from the shared catalog rows (built on first read, only once loaded).
        public SystemState State => !IsLoaded ? SystemState.Error
            : Catalog.Rows.Any(r => r.Status == RowStatus.Error) ? SystemState.Error
            : Catalog.Rows.Any(r => r.Status == RowStatus.RevertedByWindows) ? SystemState.Review : SystemState.Stable;
        public int NotificationCount => (Updates?.HasUpdate == true ? 1 : 0) + (!IsLoaded ? 0 : Catalog.Rows.Count(r => r.Status == RowStatus.Error || r.Status == RowStatus.RevertedByWindows));
        public string Version { get; } = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version.ToString(3);

        public Page CurrentPage
        {
            get => currentPage;
            private set { if (Set(ref currentPage, value)) { ShowHelp = false; Details = null; Raise(nameof(HelpTitle)); Raise(nameof(HelpSections)); MarkSeen(value); if (value == Page.Home) home?.Refresh(); if (value == Page.Profiles) profiles?.Refresh(); RaiseStatus(); Raise(nameof(CurrentContent)); (CurrentContent as ToolPageViewModel)?.OnShown(); UpdateLive(); } }
        }

        // Catalog, Home and Profiles are built on first visit (they read system state) and share the catalog rows.
        public CatalogViewModel Catalog => catalog ?? (catalog = BuildCatalog());

        // First sign-in after an OpTicX ISO install: the whole profile, confirmed in the welcome. Returns how many settings failed.
        public async System.Threading.Tasks.Task<int> ApplyProfileAsync(string id, bool laptop, string disk, Action<string, double> progress = null)
        {
            var r = new ReviewViewModel(id, Catalog.Rows, Context, runner, Localizer, _ => { });
            if (laptop) r.LeaveOutPowerHungry();
            r.LeaveOutForDisk(disk);
            await r.ApplyAsync((at, of, name) => progress?.Invoke(at == 0 ? Localizer.Text("FirstBoot.Saving")
                : at > of ? Localizer.Text("FirstBoot.Checking") : string.Format(Localizer.Text("FirstBoot.Setting"), at, of, name), Math.Min(1, at / (of + 1.0))));
            home?.Refresh(); RaiseStatus();
            return r.Result?.Errors.Count ?? 1;
        }

        public void OpenReview(string id)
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

        readonly Dictionary<Page, object> tools = new Dictionary<Page, object>();
        HomeToolsViewModel homeTools;
        HomeToolsViewModel HomeTools => homeTools ?? (homeTools = new HomeToolsViewModel(Localizer, confirm, s => Context?.Log?.Invoke(s),
            new OpTicX.Engine.Tools.WindowsProcessList(), new OpTicX.Engine.Tools.WindowsStartupItems())
            { StartupChanged = (name, on) => Context?.Engine?.Accept(OpTicX.Engine.Changes.Scope.User, "startup-item:" + name, on ? "on" : "off") });

        // Pages built once each; null = not one of these.
        object Tool(Page p)
        {
            if (tools.TryGetValue(p, out var v)) return v;
            switch (p)
            {
                case Page.Privacy: v = new CatalogSliceViewModel(p, Catalog.Rows, Context, Localizer, runner, confirm); break;
                case Page.Graphics: case Page.Disks: case Page.Featured: case Page.Info: v = new CatalogSliceViewModel(p, Catalog.Rows, Context, Localizer, runner, confirm, null, x => Navigate.Execute(x)); break;
                case Page.Debloat: v = new CatalogSliceViewModel(p, Catalog.Rows, Context, Localizer, runner, confirm, HomeTools); break;
                case Page.Services: v = new ServicesViewModel(Context, Localizer, runner, confirm, () => Catalog.RefreshAll.Execute(null)); break;
                case Page.Programs: v = new ProgramsViewModel(Context, Localizer, runner, confirm, OpenUrl, x => Navigate.Execute(x), () => Catalog.RefreshAll.Execute(null)); break;
                case Page.Cleanup: v = new CleanupViewModel(Context, Localizer, runner, confirm); break;
                case Page.GameGpu: v = new GameGpuViewModel(Context, Localizer, runner, () => PickGame()); break;
                case Page.GameLatency: v = new GameLatencyViewModel(Context, Localizer, runner, () => PickGame()); break;
                case Page.GpuTuning: v = new GpuTuningViewModel(Context, Localizer, runner, confirm); break;
                case Page.Defender: v = new DefenderViewModel(Context, Localizer, runner, confirm, () => { Catalog.Search = "Defender"; Catalog.Filter = CatalogFilter.All; CurrentPage = Page.Catalog; }); break;
                case Page.Streaming: v = new StreamingViewModel(Context, Localizer, runner, confirm, () => Catalog.RefreshAll.Execute(null), key => Toast?.Invoke(Localizer.Text(key))); break;
                case Page.Latency: v = new LatencyViewModel(Context, Localizer, runner, confirm, () => Catalog.RefreshAll.Execute(null)); break;
                case Page.Fps: v = new FpsViewModel(Context, Localizer, runner, confirm); break;
                case Page.Interrupts: v = new InterruptsViewModel(Context, Localizer, runner, confirm, () => Catalog.RefreshAll.Execute(null)); break;
                case Page.UsbRate: v = new UsbRateViewModel(Context, Localizer, runner, confirm, OpenUrl, () => PickZip(), () => Navigate.Execute(Page.Mouse), () => Catalog.RefreshAll.Execute(null)); break;
                case Page.NvidiaProfiles: v = new NvidiaProfilesViewModel(Context, Localizer, runner, confirm, OpenUrl, NipFolder) { changed = () => Catalog.RefreshAll.Execute(null) }; break;
                case Page.IntelApo: v = new IntelApoViewModel(Context, Localizer, runner, confirm, OpenUrl); break;
                case Page.RadeonProfiles: v = new RadeonProfilesViewModel(Context, Localizer, runner, confirm, OpenUrl); break;
                case Page.Ryzen: v = new RyzenViewModel(Context, Localizer, runner, confirm, OpenUrl, x => Navigate.Execute(x), () => PickGame()); break;
                case Page.Repairs: v = new RepairsViewModel(Context, Localizer, runner, confirm, OpenUrl); break;
                case Page.Diagnostics: v = new DiagnosticsViewModel(Context, Localizer, runner, n => SavePath(n)); break;
                case Page.Log: v = new LogViewModel(Context, Localizer, runner, confirm, n => SavePath(n), () => Catalog.RefreshAll.Execute(null)); break;
                default: return null;
            }
            return tools[p] = v;
        }

        // Facts Home lists under «Por revisar»: text key, value and the page that helps. Read off the UI thread.
        IReadOnlyList<ReviewFact> HomeFacts(HardwareInfo hw)
        {
            var list = new List<ReviewFact>();
            try
            {
                var ram = hw != null && hw.Ram.Count > 0 && Context.OverclockContent != null ? OpTicX.Engine.Overclock.RamAnalysis.Analyze(hw, Context.OverclockContent).Issues : new List<OpTicX.Engine.Overclock.RamIssue>();
                if (ram.Any(i => i == OpTicX.Engine.Overclock.RamIssue.BelowRated || i == OpTicX.Engine.Overclock.RamIssue.BelowPartNumber)) list.Add(new ReviewFact("Ram", "", Page.Overclock));
                if (ram.Contains(OpTicX.Engine.Overclock.RamIssue.SameChannel)) list.Add(new ReviewFact("RamChannel", "", Page.Overclock));
            }
            catch (Exception) { }
            foreach (var e in Context.Diagnostics?.Errors(7) ?? new OpTicX.Engine.Tools.ErrorGroup[0])
                if (e.Kind == "gpu-reset" || e.Kind == "power-loss" || e.Kind == "hardware") list.Add(new ReviewFact(e.Kind, e.Count.ToString(), Page.Diagnostics));
            try
            {
                // Game Mode is recommended on; it stays the user's choice (the catalog option undoes or redoes it).
                if (Context.Registry != null && Context.Registry.GetValue(@"HKCU\Software\Microsoft\GameBar", "AutoGameModeEnabled") is int gm && gm == 0)
                    list.Add(new ReviewFact("GameMode", "", Page.Catalog));
                // Laptops are wired x8 or x4 at the factory even when the chip supports x16, so only desktops are told.
                if (Context.Registry != null && hw != null && !hw.IsLaptop)
                    foreach (var g in OpTicX.Engine.Tools.PcieLinks.Gpus(Context.Registry, OpTicX.Engine.Tools.PcieLinks.FromWindows))
                        if (g.Narrow) list.Add(new ReviewFact("Pcie", g.Name + ": x" + g.Width + " / x" + g.MaxWidth, null));
            }
            catch (Exception) { }
            var braked = OpTicX.Engine.SystemAccess.BrakeFile.Read(Context.BrakeFile);
            if (braked != null && DateTime.Now - braked.At < TimeSpan.FromDays(1)) list.Insert(0, new ReviewFact("Brake", Describe(braked), Page.Power));
            if (Context.Registry != null && OpTicX.Engine.Tools.TestMode.On(Context.Registry)) list.Add(new ReviewFact("TestMode", "", null));
            if (Context.Registry != null && OpTicX.Engine.Tools.PendingRestart.Any(Context.Registry)) list.Add(new ReviewFact("Restart", "", null));
            return list;
        }

        CatalogViewModel BuildCatalog()
        {
            var c = new CatalogViewModel(Context, Localizer, runner, confirm, readingLater ? Context.Catalog.Tweaks.Where(t => t.Id != null).ToDictionary(t => t.Id, t => new TweakReading { Status = RowStatus.NotApplied }) : readings);
            c.Go = new RelayCommand(p => Navigate.Execute(p));
            foreach (var r in c.Rows)
                r.PropertyChanged += (s, e) => { if (e.PropertyName == nameof(TweakRowViewModel.Status)) { Raise(nameof(State)); Raise(nameof(NotificationCount)); RaiseStatus(); } };
            c.Refreshed += () => { if (currentPage == Page.Home) home?.Refresh(); if (currentPage == Page.Profiles) profiles?.Refresh(); };
            return c;
        }

        public object CurrentContent =>
            currentPage == Page.Settings ? Settings
            : IsLoaded && Tool(currentPage) is object tool ? tool
            : currentPage == Page.Catalog && IsLoaded ? Catalog
            : currentPage == Page.Home && IsLoaded ? home ?? (home = new HomeViewModel(Catalog.Rows, Context.ProfileFile, Localizer, () => Navigate.Execute(Page.Profiles), OpenReview,
                    live ?? (live = liveFactory()), Context.Activity, Context.Hardware, WindowsName, userName)
                    { Tools = HomeTools, Facts = HomeFacts, Open = p => { Navigate.Execute(p); if (p == Page.Overclock && overclock != null) overclock.Tab = "cpu"; }, Options = Settings.Options })
            : currentPage == Page.Profiles && IsLoaded ? profiles ?? (profiles = new ProfilesViewModel(Catalog.Rows, Context, runner, Localizer, WindowsName))
            : currentPage == Page.Network && IsLoaded ? network ?? (network = new NetworkViewModel(Catalog.Rows, Localizer, NetworkReader, Pinger,
                    Context.Commands, t => Toast?.Invoke(t)))
            : currentPage == Page.Monitor && IsLoaded ? monitor ?? (monitor = new MonitorViewModel(live ?? (live = liveFactory()), () => Context.System?.TotalRamBytes ?? 0, Localizer))
            : currentPage == Page.Bios && IsLoaded ? bios ?? (bios = new BiosViewModel(Context.Firmware, Context.Hardware, Context.OverclockContent, Context.BiosContent, Context.Commands,
                    confirm, () => Navigate.Execute(Page.Overclock), Localizer, t => Toast?.Invoke(t), null, OpenCatalogItem, OpenUrl) { DoneFile = userDir == null ? null : System.IO.Path.Combine(userDir, "bios-done.txt") })
            : currentPage == Page.Mouse && IsLoaded ? mouse ?? (mouse = new MouseTestViewModel(Localizer, s => Context?.Log?.Invoke(s)))
            : currentPage == Page.Power && IsLoaded && Context.PowerSettings != null ? power ?? (power = new PowerViewModel(Context.PowerSettings, Context.PowerNotes, Context, runner, Localizer, null, Analysis, confirm))
            : currentPage == Page.Drivers && IsLoaded && Context.DriverStore != null && Context.DriverNotes != null && Context.DriverCleaner != null
                ? drivers ?? (drivers = new DriversViewModel(Context.DriverStore, Context.DriverNotes, Context.DriverCleaner, runner, Localizer, confirm))
            : currentPage == Page.Overclock && IsLoaded && Context.Hardware != null && Context.OverclockContent != null
                ? overclock ?? (overclock = new OverclockViewModel(Context, runner, Localizer, confirm, PowerStatus.OnBattery,
                    url => Process.Start(url), path => Process.Start(path), () => Navigate.Execute(Page.Power), null, live ?? (live = liveFactory()), Analysis, () => Navigate.Execute(Page.Bios)))
            : null;
    }
}
