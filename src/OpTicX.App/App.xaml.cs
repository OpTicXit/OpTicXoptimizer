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

        protected override void OnExit(ExitEventArgs e) { tray?.Dispose(); vm?.EndLive(); base.OnExit(e); }
        // Signing out must never be held back by a window that hides instead of closing.
        protected override void OnSessionEnding(SessionEndingCancelEventArgs e) { quitting = true; base.OnSessionEnding(e); }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            software = e.Args.Contains(DrawingLoss.SoftwareArg);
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
            localizer.Resource = k => TryFindResource(k) as string;
            // One window per copy of the app: opening it again brings back the one that is already there, hidden or not.
            var first = true;
            try { showMe = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, @"Local\OpTicXoptimizer-" + CopyId(), out first); }
            catch (Exception ex) when (ex is UnauthorizedAccessException || ex is System.Threading.WaitHandleCannotBeOpenedException) { } // the name is taken by something else: open as always
            // With --software the copy that lost the graphics card may still be closing: not a second window.
            if (!first && !software && !e.Args.Contains(RestartArg)) { if (!e.Args.Contains(StartupTask.HiddenArg)) showMe.Set(); Shutdown(); return; }
            options = new AppOptions(AppOptions.DefaultFile);
            ApplyTheme(options); // before the first window: no style has read a colour yet
            Draw(software || options.SoftwareDrawing);
            var hidden = e.Args.Contains(StartupTask.HiddenArg);
            var intro = hidden ? null : new Views.IntroWindow();
            MainWindow = null; // the intro is not the app's window: dialogs and the startup-failure check use the real one
            // The catalog and system detection load in the background while the intro plays, so its spinner keeps turning.
            var context = System.Threading.Tasks.Task.Run(() => CliContext.CreateDefault(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "catalog")));
            // So does the state of every option: read on the window's own thread it froze the app for seconds, longer with a game running.
            var readings = System.Threading.Tasks.Task.Run(async () =>
            {
                var c = await context;
                try { c.Live?.End(); } catch (Exception ex) { LogError("live", ex); } // left over from a crash: put back before reading
                return CatalogViewModel.ReadAll(c);
            });
            async void Open()
            {
                try
                {
                    System.Collections.Generic.IReadOnlyDictionary<string, TweakReading> read = null;
                    try { read = await readings; } catch { } // a failure surfaces below, through MainViewModel's load-error page
                    vm = new MainViewModel(() => context.GetAwaiter().GetResult(), localizer,
                        msg => ConfirmDialog.Ask(MainWindow, msg, T("Dialog.Yes"), T("Dialog.No")),
                        startSelfUpdate: StartSelfUpdate, readings: read);
                    vm.Settings.Options = options;
                    vm.Settings.Startup = StartupTask.CreateDefault(System.Reflection.Assembly.GetExecutingAssembly().Location);
                    vm.Settings.SoftwareDrawingChanged = Draw;
                    vm.Settings.RestartApp = new RelayCommand(_ => Restart(RestartArg));
                    var w = new MainWindow { DataContext = vm };
                    Place(w);
                    var shown = false;
                    async void Show()
                    {
                        if (tray != null) tray.Visible = false;
                        w.Show();
                        if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal;
                        w.Activate();
                        if (shown) return;
                        shown = true; // the first time only, also when it started hidden: these talk to the user
                        if (await vm.RunImportantUpdateAsync()) return; // Windows restarts in a few seconds
                        vm.OnStartupArgs(e.Args);
                        // The previous version goes once the runner that started us has exited.
                        if (e.Args.Contains(OpTicX.Engine.Update.SelfUpdate.AfterUpdateArg))
                            _ = System.Threading.Tasks.Task.Delay(5000).ContinueWith(_ => OpTicX.Engine.Update.UpdateInstaller.CleanOld(
                                OpTicX.Engine.Update.UpdateInstaller.DefaultUpdatesRoot, OpTicX.Engine.Install.Installer.CreateDefault().TargetDir));
                        var updates = vm.Updates;
                        _ = System.Threading.Tasks.Task.Delay(3000).ContinueWith(_ => updates.CheckAsync(true), System.Threading.Tasks.TaskScheduler.FromCurrentSynchronizationContext());
                    }
                    void Hide()
                    {
                        if (tray == null) tray = new TrayIcon(T, Show, () => { quitting = true; Shutdown(); });
                        tray.Visible = true;
                        w.Hide();
                    }
                    w.Closing += (_, c) =>
                    {
                        options.SaveWindow(w.RestoreBounds, w.WindowState == WindowState.Maximized);
                        if (quitting || !options.CloseToTray) return;
                        c.Cancel = true;
                        Dispatcher.BeginInvoke(new Action(() => { Hide(); tray.Tell(); })); // a window cannot change while it is closing
                    };
                    if (showMe != null) System.Threading.ThreadPool.RegisterWaitForSingleObject(showMe, (_, __) => Dispatcher.BeginInvoke(new Action(Show)), null, -1, false);
                    if (hidden) Hide(); else Show();
                }
                finally { intro?.FadeOutAndClose(); }
            }
            if (hidden) { ShutdownMode = ShutdownMode.OnMainWindowClose; Open(); return; }
            intro.Finished += (s, a) => Open();
            intro.Show();
        }

        static void LogError(string kind, object error)
        {
            try { new FileLog(CliContext.DefaultLogFile, OpTicX.Engine.SystemAccess.SecureDataDirectory.Ensure).Write("error | " + kind + " | " + System.Reflection.Assembly.GetExecutingAssembly().GetName().Version.ToString(3) + " | " + error); }
            catch (Exception) { }
        }

        // WPF cannot draw again in this process once the graphics card fails it (a game can take all its memory): start over, drawing with the processor.
        // Never in the middle of an operation: it finishes first, the window just stays still.
        void RestartWithoutGpu() => Restart(DrawingLoss.SoftwareArg);

        public const string RestartArg = "--restart";

        /// <summary>A new copy of the app replaces this one (the theme can only change on a fresh start).</summary>
        void Restart(string arg)
        {
            var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
            t.Tick += (s, a) =>
            {
                if (vm?.IsBusy == true) return;
                t.Stop();
                try
                {
                    vm?.EndLive();
                    tray?.Dispose();
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location, arg) { UseShellExecute = false })?.Dispose();
                }
                catch (Exception ex) { LogError("restart", ex); }
                System.Diagnostics.Process.GetCurrentProcess().Kill(); // a normal close would draw
            };
            t.Start();
        }

        // Picks the palette and the moving rainbow. WPF freezes a colour once a style uses it, so this works only before the first window.
        void ApplyTheme(AppOptions o)
        {
            var theme = Resources.MergedDictionaries.FirstOrDefault(d => d.Source != null && d.Source.OriginalString.EndsWith("Theme/Theme.xaml", StringComparison.OrdinalIgnoreCase));
            if (theme != null && IsLight(o.Theme))
                UsePalette(theme, () => new ResourceDictionary { Source = new Uri("/OpTicXoptimizer;component/Theme/ColorsLight.xaml", UriKind.Relative) });
            Controls.Motion.AppEnabled = o.Animations;
            Controls.ToastHost.Muted = !o.Toasts;
            // Windows' own "animation effects" switch off (or OpTicX's) means no moving rainbow either.
            if (!o.Rainbow || !Controls.Motion.Enabled || !(TryFindResource("Rainbow.Colors") is System.Windows.Media.Color[] colors)) return;
            Resources["Accent.Cool"] = Controls.Rainbow.Create(colors, out var clock);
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

        static bool IsLight(string theme)
        {
            if (theme == "light") return true;
            if (theme != "system") return false;
            try { return Equals(Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 0), 1); }
            catch (Exception) { return false; }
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
        void StartSelfUpdate(string staging)
        {
            var exe = OpTicX.Engine.Update.UpdateInstaller.PrepareRunner(staging);
            var args = "--self-update \"" + staging + "\" --wait " + System.Diagnostics.Process.GetCurrentProcess().Id;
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
                    try { StartupTask.Remove(); } catch (Exception ex) { log("error | uninstall | " + ex.Message); }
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
