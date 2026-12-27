using System;
using System.Linq;
using System.Globalization;
using System.IO;
using OpTicX.Engine.Install;
using System.Windows;
using OpTicX.App.Controls;
using OpTicX.App.Infrastructure;
using OpTicX.App.ViewModels;
using OpTicX.Engine.Engine;

namespace OpTicX.App
{
    public partial class App : Application
    {
        MainViewModel vm;
        AppOptions options;
        TrayIcon tray;
        System.Threading.EventWaitHandle showMe;
        bool quitting, software, drawingLost, telling;
        Action reopen; // set once the main window exists

        protected override void OnExit(ExitEventArgs e) { tray?.Dispose(); vm?.EndLive(); base.OnExit(e); }
        // Signing out must never be held back by a window that hides instead of closing.
        protected override void OnSessionEnding(SessionEndingCancelEventArgs e) { quitting = true; base.OnSessionEnding(e); }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            software = e.Args.Contains(DrawingLoss.SoftwareArg);
            // Windows notes which code the start uses and gets it ready on another core next time. Only in the folder that just administrators can write.
            try { if (Directory.Exists(CliContext.DataDir)) { System.Runtime.ProfileOptimization.SetProfileRoot(CliContext.DataDir); System.Runtime.ProfileOptimization.StartProfile("start.jit"); } }
            catch (Exception) { }
            // Any other thread: Windows closes the app, but the log says why.
            AppDomain.CurrentDomain.UnhandledException += (s, a) => LogError("crash", a.ExceptionObject);
            // Last resort for an elevated app: log, tell the user, keep running.
            DispatcherUnhandledException += (s, a) =>
            {
                a.Handled = true;
                if (drawingLost) return; // already on its way to a new start; every frame would report it again
                LogError("unhandled", a.Exception);
                if (DrawingLoss.Is(a.Exception)) { drawingLost = true; if (!software) { RestartWithoutGpu(); return; } }
                if (telling) return; // one message at a time
                telling = true;
                try { MessageBox.Show(TryFindResource("App.UnexpectedError") as string ?? a.Exception.Message, "OpTicXoptimizer", MessageBoxButton.OK, MessageBoxImage.Warning); }
                finally { telling = false; }
                // No window yet (startup failed): staying alive would leave an invisible process per launch.
                if (ShutdownMode != ShutdownMode.OnExplicitShutdown && !(MainWindow?.IsVisible ?? false) && tray?.Visible != true) Shutdown(1);
            };
            var settings = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OpTicXoptimizer", "language.txt");
            var localizer = new Localizer(settings, CultureInfo.CurrentUICulture);
            ApplyLanguage(localizer.Language);
            localizer.LanguageChanged += (s, a) => ApplyLanguage(localizer.Language);
            if (e.Args.Contains("--uninstall")) { ShutdownMode = ShutdownMode.OnExplicitShutdown; RunUninstall(); Shutdown(); return; }
            if (e.Args.Contains(StartupTask.KeepArg))
            {
                ShutdownMode = ShutdownMode.OnExplicitShutdown;
                System.Threading.Tasks.Task.Run(new Action(KeepOnly)).ContinueWith(_ => Dispatcher.BeginInvoke(new Action(Shutdown)));
                return;
            }
            localizer.Resource = k => TryFindResource(k) as string;
            // One window per copy of the app: opening it again brings back the one that is already there, hidden or not.
            var first = true;
            try { showMe = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, @"Local\OpTicXoptimizer-" + CopyId(), out first); }
            catch (Exception ex) when (ex is UnauthorizedAccessException || ex is System.Threading.WaitHandleCannotBeOpenedException) { } // the name is taken by something else: open as always
            // With --software the copy that lost the graphics card may still be closing: not a second window.
            if (!first && !software) { if (!e.Args.Contains(StartupTask.HiddenArg)) showMe.Set(); Shutdown(); return; }
            options = new AppOptions(AppOptions.DefaultFile);
            Draw(software || options.SoftwareDrawing); // first: without the graphics card nothing is set in motion
            ApplyTheme(options, true);
            var hidden = e.Args.Contains(StartupTask.HiddenArg);
            // First sign-in after an OpTicX ISO install: the welcome comes first, with the profile picked in the edition list. Nothing applies from here.
            var picked = !hidden && e.Args.Contains(IsoProfile.FirstBootArg) ? IsoProfile.Take(IsoProfile.DefaultFile) : null;
            string review = null;
            var ready = !hidden && picked == null && e.Args.Contains(StartupTask.ReadyArg);
            Views.ReadyWindow card = null;
            var intro = hidden || ready || picked != null ? null : new IntroThread(ex => LogError("intro", ex));
            // The catalog and system detection load in the background while the intro plays.
            var context = System.Threading.Tasks.Task.Run(() => CliContext.CreateDefault(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "catalog")));
            // So does the state of every option: read on the window's own thread it froze the app for seconds, longer with a game running.
            var calm = System.Threading.Tasks.Task.Run(async () =>
            {
                var c = await context;
                var confirm = StartupTask.Confirm(System.Reflection.Assembly.GetExecutingAssembly().Location);
                if (confirm.Available) c.OpenAtNextSignIn = () => confirm.Set(true);
                if (c.GpuFan != null) c.GpuFan.Guard = StartFanGuard;
                try { c.Live?.End(); } catch (Exception ex) { LogError("live", ex); } // left over from a crash: put back before reading
                return c;
            });
            KeepResult kept = null;
            var readings = System.Threading.Tasks.Task.Run(async () => ReadAndKeep(await calm, options.KeepOptions, out kept));
            System.Threading.Tasks.Task making = null, building = null;
            System.Threading.Tasks.Task Made() => making ?? (making = Make());
            System.Threading.Tasks.Task Built() => building ?? (building = Build());
            // The states come in when they are read; until then nothing is shown or applied.
            async System.Threading.Tasks.Task Build()
            {
                await Made();
                System.Collections.Generic.IReadOnlyDictionary<string, TweakReading> read = null;
                try { read = await readings; } catch { } // a failure surfaces through MainViewModel's load-error page
                vm.ShowReadings(read);
            }
            async System.Threading.Tasks.Task Make()
            {
                try { await calm; } catch { }
                vm = new MainViewModel(() => context.GetAwaiter().GetResult(), localizer,
                    msg => ConfirmDialog.Ask(MainWindow, msg, T("Dialog.Yes"), T("Dialog.No")),
                    startSelfUpdate: StartSelfUpdate, readingLater: true);
                vm.Settings.Options = options;
                vm.Settings.Startup = StartupTask.CreateDefault(System.Reflection.Assembly.GetExecutingAssembly().Location);
                vm.Settings.KeepChanged = KeepAtSignIn;
                vm.Settings.SoftwareDrawingChanged = Draw;
                vm.Settings.LookChanged = () => Dispatcher.BeginInvoke(new Action(() => { if (reopen != null) reopen(); else ApplyTheme(options); })); // after the click that asked for it
            }
            async void Open()
            {
                try
                {
                    await Made();
                    bool shown = false, ending = false;
                    MainWindow w = null; // the lambdas below always mean the one in use
                    w = Create();
                    Place(w);
                    // A style keeps the colours it was made with, so the new look comes with a new window: same place, same page.
                    reopen = () =>
                    {
                        ApplyTheme(options);
                        var old = w;
                        w = Create();
                        w.Follow(old);
                        MainWindow = w;
                        if (old.IsVisible) w.Show();
                        old.Retire();
                    };
                    MainWindow Create()
                    {
                        var x = new MainWindow { DataContext = vm };
                        x.Closing += Closing;
                        return x;
                    }
                    void Closing(object s, System.ComponentModel.CancelEventArgs c)
                    {
                        if (s != w) return; // the one a new look replaced
                        options.SaveWindow(w.RestoreBounds, w.WindowState == WindowState.Maximized);
                        if (quitting) return;
                        if (!options.CloseToTray)
                        {
                            if (!vm.IsBusy) return;
                            c.Cancel = true;
                            Dispatcher.BeginInvoke(new Action(Quit));
                            return;
                        }
                        c.Cancel = true;
                        Dispatcher.BeginInvoke(new Action(() => { Hide(); tray.Tell(); })); // a window cannot change while it is closing
                    }
                    // Out of sight at once, but gone only when what is running has finished: a profile cut in half leaves Windows in between.
                    async void Quit()
                    {
                        ending = true;
                        if (vm.IsBusy) Hide();
                        do { await vm.FinishAsync(); await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.ApplicationIdle); } while (vm.IsBusy);
                        if (!ending) return; // opened again meanwhile
                        quitting = true; Shutdown();
                    }
                    async void Show()
                    {
                        ending = false;
                        if (tray != null) tray.Visible = false;
                        w.Show();
                        if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal;
                        w.Activate();
                        if (shown) { _ = vm.Updates.CheckAgainAsync(TimeSpan.FromMinutes(30)); return; }
                        shown = true; // the first time only, also when it started hidden: these talk to the user
                        if (await vm.RunImportantUpdateAsync()) return; // Windows restarts in a few seconds
                        _ = Dispatcher.BeginInvoke(new Action(() => TellOtherAccount(w)), System.Windows.Threading.DispatcherPriority.ApplicationIdle); // after the intro goes: it is always on top and would hide it
                        vm.TellKept(kept);
                        KeepAtSignIn(options.KeepOptions);
                        UpdateByItself();
                        vm.OnStartupArgs(e.Args);
                        if (await vm.ConfirmProfileAsync() || e.Args.Contains(StartupTask.ConfirmArg))
                            _ = System.Threading.Tasks.Task.Run(() => { try { StartupTask.Remove(StartupTask.ConfirmName); } catch (Exception ex) { LogError("confirm", ex); } }); // once
                        if (review != null) vm.OpenReview(review);
                        // The previous version goes once the runner that started us has exited.
                        if (e.Args.Contains(OpTicX.Engine.Update.SelfUpdate.AfterUpdateArg))
                            _ = System.Threading.Tasks.Task.Delay(5000).ContinueWith(_ => OpTicX.Engine.Update.UpdateInstaller.CleanOld(
                                OpTicX.Engine.Update.UpdateInstaller.DefaultUpdatesRoot, OpTicX.Engine.Install.Installer.CreateDefault().TargetDir));
                        var updates = vm.Updates;
                        _ = System.Threading.Tasks.Task.Delay(3000).ContinueWith(_ => updates.CheckAsync(true), System.Threading.Tasks.TaskScheduler.FromCurrentSynchronizationContext());
                    }
                    vm.Notice += (title, text) =>
                    {
                        if (tray?.Visible != true) vm.Say(text);
                        else if (options.Toasts) tray.Say(title, text, vm.ShowPower);
                    };
                    void Hide()
                    {
                        if (tray == null) tray = new TrayIcon(T, Show, Quit);
                        tray.Visible = true;
                        w.Hide();
                        Memory.GiveBack();
                    }
                    if (showMe != null) System.Threading.ThreadPool.RegisterWaitForSingleObject(showMe, (_, __) => Dispatcher.BeginInvoke(new Action(Show)), null, -1, false);
                    // Built behind the intro while the states were being read.
                    await Built();
                    if (intro != null) { await intro.Finished; await intro.SettleAsync(); }
                    if (hidden) Hide(); else Show();
                    // The intro goes only once the window beneath has drawn itself: fading over that work made it stutter.
                    if (!hidden) await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
                }
                finally { if (!hidden) ShutdownMode = ShutdownMode.OnLastWindowClose; intro?.FadeOutAndClose(); card?.Close(); }
            }
            async void Welcome()
            {
                CliContext setup = null; FirstBootViewModel chosen = null;
                var welcome = new Views.FirstBootWindow(T,
                    () => { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:network") { UseShellExecute = true })?.Dispose(); } catch (Exception ex) { LogError("first-boot", ex); } },
                    () =>
                    {
                        try { StartupTask.Ready(System.Reflection.Assembly.GetExecutingAssembly().Location).Set(true); } catch (Exception ex) { LogError("first-boot", ex); }
                        setup.Commands.Run("shutdown.exe", "/r /t 1"); // with a time, Windows does not wait for other programs
                    });
                // The app opens as usual after it. While this window is still there, so the app does not end between the two.
                welcome.Closing += (s, c) =>
                {
                    if (c.Cancel || welcome.Restarting) return;
                    if (welcome.Review) review = chosen.Profile;
                    MainWindow = null;
                    ShutdownMode = ShutdownMode.OnExplicitShutdown; // the intro does not count as a window of the app
                    intro = new IntroThread(ex => LogError("intro", ex));
                    Open();
                };
                welcome.Show();
                try
                {
                    setup = await context;
                    var use = IsoProfile.TakeUse(IsoProfile.DefaultUseFile);
                    welcome.Ready(chosen = new FirstBootViewModel(setup, localizer, picked, use ?? setup.System?.IsLaptop == true, setup.System?.SystemDisk,
                        async (profile, laptop, disk, tell) => { await Built(); return await vm.ApplyProfileAsync(profile, laptop, disk, tell); }));
                    await Built();
                    if (!welcome.IsVisible) return;
                    vm.ResumeLive(); // the parts in the corner: Home's own readings
                    welcome.ShowParts(vm.CurrentContent as HomeViewModel);
                }
                catch (Exception ex) { LogError("first-boot", ex); if (setup == null) welcome.Close(); } // the app itself shows what failed to load
            }
            async void Ready()
            {
                var opening = false;
                card = new Views.ReadyWindow(T, () => { opening = true; Open(); },
                    url => { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true })?.Dispose(); } catch (Exception ex) { LogError("ready", ex); } });
                card.Closed += (s, a) => { if (!opening) Shutdown(); };
                MainWindow = null;
                card.Show();
                try
                {
                    await System.Threading.Tasks.Task.Run(() => StartupTask.Remove(StartupTask.ReadyName)); // once
                    var c = await context;
                    var hw = await System.Threading.Tasks.Task.Run(() => c.Hardware.Read());
                    card.ShowPc(string.Join("\n", new[] { hw.Cpu?.Name, string.Join(" + ", hw.Gpus.Select(g => g.Name)), hw.TotalRamBytes > 0 ? Math.Round(hw.TotalRamBytes / 1073741824.0) + " GB RAM" : null }.Where(x => !string.IsNullOrWhiteSpace(x))));
                }
                catch (Exception ex) { LogError("ready", ex); }
            }
            if (picked != null) { Welcome(); return; }
            if (ready) { Ready(); return; }
            if (hidden) { ShutdownMode = ShutdownMode.OnMainWindowClose; Open(); return; }
            Open();
        }

        /// <summary>The state of every option. What Windows undid since the last time is put back first, so the app opens with it already in place.</summary>
        static System.Collections.Generic.IReadOnlyDictionary<string, TweakReading> ReadAndKeep(CliContext c, bool keep, out KeepResult kept)
        {
            kept = null;
            var restored = c.Engine.Kept?.ForgetIfRestored() == true;
            var read = CatalogViewModel.ReadAll(c);
            try
            {
                c.Engine.Learn(c.Catalog.Tweaks.Where(t => t.Id != null && t.Type == "toggle" && read.TryGetValue(t.Id, out var r) && r.Status == RowStatus.Applied && !r.Gone && !r.FromWindows));
                if (!keep || restored) return read;
                kept = Keeper.Run(c, read.Where(r => r.Value.Status == RowStatus.RevertedByWindows).Select(r => r.Key).ToList());
                var again = new System.Collections.Generic.HashSet<string>(kept.Back.Concat(kept.Failed));
                if (kept.Driver > 0) foreach (var t in c.Catalog.Tweaks.Where(t => t.Changes?.Any(x => x.NvidiaSetting != null) == true)) again.Add(t.Id);
                if (again.Count == 0) return read;
                var all = read.ToDictionary(r => r.Key, r => r.Value);
                foreach (var r in CatalogViewModel.ReadAll(c, only: c.Catalog.Tweaks.Where(t => again.Contains(t.Id)).ToList())) all[r.Key] = r.Value;
                return all;
            }
            catch (Exception ex) { LogError("keep", ex); return read; }
        }

        /// <summary>Started by Windows at sign-in: no window. An app that is already open did this when it opened.</summary>
        static void KeepOnly()
        {
            try
            {
                if (!new AppOptions(AppOptions.DefaultFile).KeepOptions) return;
                if (System.Threading.EventWaitHandle.TryOpenExisting(@"Local\OpTicXoptimizer-" + CopyId(), out var open)) { open.Dispose(); return; }
                using (var me = System.Diagnostics.Process.GetCurrentProcess()) me.PriorityClass = System.Diagnostics.ProcessPriorityClass.BelowNormal;
                var c = CliContext.CreateDefault(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "catalog"));
                if (c.Engine.Kept?.Any == true && c.Live?.Active != true) ReadAndKeep(c, true, out _);
            }
            catch (Exception ex) { LogError("keep", ex); }
        }

        static void KeepAtSignIn(bool on) => System.Threading.Tasks.Task.Run(() =>
        {
            try { var t = StartupTask.Keep(System.Reflection.Assembly.GetExecutingAssembly().Location); if (t.IsOn != on && (t.Available || !on)) t.Set(on); }
            catch (Exception ex) { LogError("keep", ex); }
        });

        // Also here, not only when installing: who comes from a version without it gets it too.
        static void UpdateByItself() => System.Threading.Tasks.Task.Run(() =>
        {
            try { StartupTask.EnsureAutoUpdate(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "OpTicX.Cli.exe")); }
            catch (Exception ex) { LogError("autoupdate", ex); }
        });

        static void LogError(string kind, object error)
        {
            try { new FileLog(CliContext.DefaultLogFile, OpTicX.Engine.SystemAccess.SecureDataDirectory.Ensure).Write("error | " + kind + " | " + System.Reflection.Assembly.GetExecutingAssembly().GetName().Version.ToString(3) + " | " + error); }
            catch (Exception) { }
        }

        // WPF cannot draw again in this process once the graphics card fails it (a game can take all its memory): start over, drawing with the processor.
        // Never in the middle of an operation: it finishes first, the window just stays still.
        void RestartWithoutGpu() => Restart(DrawingLoss.SoftwareArg);

        /// <summary>A new copy of the app replaces this one.</summary>
        void Restart(string arg)
        {
            var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
            t.Tick += (s, a) =>
            {
                if (vm?.IsBusy == true) return;
                t.Stop();
                try
                {
                    if (MainWindow is MainWindow open) options.SaveWindow(open.RestoreBounds, open.WindowState == WindowState.Maximized);
                    vm?.EndLive();
                    tray?.Dispose();
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location, arg) { UseShellExecute = false })?.Dispose();
                }
                catch (Exception ex) { LogError("restart", ex); }
                System.Diagnostics.Process.GetCurrentProcess().Kill(); // a normal close would draw
            };
            t.Start();
        }

        // Puts in the palette and the moving rainbow. WPF freezes a colour once a style uses it, so the whole theme is loaded again: windows made after this wear it.
        void ApplyTheme(AppOptions o, bool first = false)
        {
            var look = Palettes.Look(o.Theme);
            Controls.Festive.On = o.Christmas;
            var theme = Resources.MergedDictionaries.FirstOrDefault(d => d.Source != null && d.Source.OriginalString.EndsWith("Theme/Theme.xaml", StringComparison.OrdinalIgnoreCase));
            if (theme != null)
            {
                var fresh = first ? theme : new ResourceDictionary { Source = new Uri("/OpTicXoptimizer;component/Theme/Theme.xaml", UriKind.Relative) };
                if (look != "dark" || o.Palette != Palettes.Original || o.Christmas) UsePalette(fresh, () => Palettes.Load(look, o.Palette, o.Christmas));
                Resources.Remove("Accent.Cool"); // the rainbow of the look before
                Resources.MergedDictionaries[Resources.MergedDictionaries.IndexOf(theme)] = fresh;
            }
            Controls.Festive.Wear(Resources, look);
            Controls.Sparkline.ThemeChanged();
            Controls.Motion.AppEnabled = o.Animations;
            Controls.ToastHost.Muted = !o.Toasts;
            // Windows' own "animation effects" switch off (or OpTicX's) means no moving rainbow either.
            if (!o.Rainbow || !Controls.Motion.Enabled || Controls.Motion.Light || !(TryFindResource("Rainbow.Colors") is System.Windows.Media.Color[] colors)) { Controls.Rainbow.FollowFocus(this, null); return; }
            System.Windows.Media.Animation.AnimationClock clock;
            if (o.Christmas) { var candy = Controls.Rainbow.Candy(Palettes.CandyColors(look, Resources), out clock); Controls.Rainbow.Slide(candy, clock); Resources["Accent.Cool"] = candy; }
            else Resources["Accent.Cool"] = Controls.Rainbow.Create(colors, out clock);
            Controls.Rainbow.FollowFocus(this, clock);
        }

        /// <summary>Replaces every copy of Colors.xaml under <paramref name="d"/>: Controls and Components merge their own.</summary>
        public static void UsePalette(ResourceDictionary d, Func<ResourceDictionary> palette)
        {
            for (var i = 0; i < d.MergedDictionaries.Count; i++)
            {
                var m = d.MergedDictionaries[i];
                if (m.Source != null && m.Source.OriginalString.EndsWith("Colors.xaml", StringComparison.OrdinalIgnoreCase)) d.MergedDictionaries[i] = palette();
                else UsePalette(m, palette);
            }
        }

        static void Draw(bool software) => System.Windows.Media.RenderOptions.ProcessRenderMode = software ? System.Windows.Interop.RenderMode.SoftwareOnly : System.Windows.Interop.RenderMode.Default;

        // Two copies in different folders are two apps.
        static string CopyId()
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(System.Reflection.Assembly.GetExecutingAssembly().Location.ToUpperInvariant())), 0, 8);
        }

        void Place(Window w)
        {
            var r = options.Window(new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight), out var max);
            if (r == null) return;
            w.WindowStartupLocation = WindowStartupLocation.Manual;
            w.Left = r.Value.Left; w.Top = r.Value.Top; w.Width = r.Value.Width; w.Height = r.Value.Height;
            if (max) w.WindowState = WindowState.Maximized;
        }

        // Runs the new version's CLI from the admin-only updates folder (never %TEMP%: the elevated runner
        // must not load DLLs a normal user could plant), then closes the app so the folder can be swapped.
        // Waits for this app to end and gives the fan back to the card, also when it is ended by force.
        static void StartFanGuard()
        {
            using (var me = System.Diagnostics.Process.GetCurrentProcess())
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "OpTicX.Cli.exe"), "--fan-guard " + me.Id)
                    { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Environment.SystemDirectory })?.Dispose();
        }

        /// <summary>Opened with another account's password: said once, because what is personal goes to that account.</summary>
        void TellOtherAccount(Window owner)
        {
            var other = OpTicX.Engine.SystemAccess.SessionAccount.Other();
            if (other == null) return;
            var told = Path.Combine(Path.GetDirectoryName(AppOptions.DefaultFile), "other-account.txt");
            if (File.Exists(told)) return;
            MessageBox.Show(owner, string.Format(T("App.OtherAccount"), other), "OpTicXoptimizer", MessageBoxButton.OK, MessageBoxImage.Information);
            try { Directory.CreateDirectory(Path.GetDirectoryName(told)); File.WriteAllText(told, ""); } catch (Exception ex) { LogError("account", ex); }
        }

        void StartSelfUpdate(string staging)
        {
            var exe = OpTicX.Engine.Update.UpdateInstaller.PrepareRunner(staging);
            // Tell the runner the folder this app runs from, so a portable ZIP copy updates in place instead of Program Files.
            var here = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "."); // a final \ would swallow the closing quote
            var args = "--self-update \"" + staging + "\" --wait " + System.Diagnostics.Process.GetCurrentProcess().Id + " --dir \"" + here + "\"";
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe, args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = Path.GetDirectoryName(exe),
            })?.Dispose();
            quitting = true;
            Shutdown();
        }

        string T(string k) => TryFindResource(k) as string ?? k;

        void RunUninstall()
        {
            Action<string> log = m => { try { CliContext.CreateDefault(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "catalog")).Log?.Invoke(m); } catch { } };
            UninstallFlow.Run(
                () => ConfirmDialog.AskUninstall(null, T("Uninstall.Ask")),
                () =>
                {
                    try { return Cli.Run(new[] { "--revert-all" }, CliContext.CreateDefault(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "catalog")), TextWriter.Null); }
                    catch (Exception ex) { log("error | uninstall | " + ex); return 1; }
                },
                () =>
                {
                    CloseOtherWindow();
                    try { StartupTask.Remove(); StartupTask.Remove(StartupTask.ReadyName); StartupTask.Remove(StartupTask.ConfirmName); StartupTask.Remove(StartupTask.KeepName); StartupTask.Remove(StartupTask.UpdateName); StartupTask.Remove(StartupTask.AutoUpdateName); new OpTicX.Engine.Tools.DesktopMenu(new OpTicX.Engine.SystemAccess.WindowsRegistry(), "").Set(false); } catch (Exception ex) { log("error | uninstall | " + ex.Message); }
                    try { Installer.CreateDefault().Uninstall(); }
                    catch (Exception ex) { log("error | uninstall | " + ex); throw; }
                },
                k => MessageBox.Show(T(k), "OpTicXoptimizer", MessageBoxButton.OK, k == "Uninstall.Done" ? MessageBoxImage.Information : MessageBoxImage.Warning));
        }

        // Hidden next to the clock it would keep the folder in use.
        static void CloseOtherWindow()
        {
            using (var me = System.Diagnostics.Process.GetCurrentProcess())
                foreach (var p in System.Diagnostics.Process.GetProcessesByName(me.ProcessName))
                    using (p)
                        try { if (p.Id != me.Id && string.Equals(p.MainModule.FileName, me.MainModule.FileName, StringComparison.OrdinalIgnoreCase)) { p.Kill(); p.WaitForExit(5000); } }
                        catch (Exception e) when (e is InvalidOperationException || e is System.ComponentModel.Win32Exception) { }
        }

        void ApplyLanguage(string lang) =>
            ReplaceStrings(Resources, new ResourceDictionary { Source = new Uri("Strings/Strings." + lang + ".xaml", UriKind.Relative) });

        // Finds the strings dictionary by its Source, so other merged dictionaries (Theme, Brand) are never replaced.
        public static void ReplaceStrings(ResourceDictionary root, ResourceDictionary strings)
        {
            var list = root.MergedDictionaries;
            var i = list.ToList().FindIndex(d => d.Source != null && d.Source.OriginalString.IndexOf("Strings/Strings.", StringComparison.OrdinalIgnoreCase) >= 0);
            if (i >= 0) list[i] = strings; else list.Add(strings);
        }
    }
}
