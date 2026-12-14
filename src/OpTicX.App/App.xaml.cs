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
        bool quitting;

        protected override void OnExit(ExitEventArgs e) { tray?.Dispose(); vm?.EndLive(); base.OnExit(e); }
        // Signing out must never be held back by a window that hides instead of closing.
        protected override void OnSessionEnding(SessionEndingCancelEventArgs e) { quitting = true; base.OnSessionEnding(e); }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            // Last resort for an elevated app: log, tell the user, keep running.
            DispatcherUnhandledException += (s, a) =>
            {
                vm?.Context?.Log?.Invoke("error | unhandled | " + a.Exception);
                MessageBox.Show(TryFindResource("App.UnexpectedError") as string ?? a.Exception.Message, "OpTicXoptimizer", MessageBoxButton.OK, MessageBoxImage.Warning);
                a.Handled = true;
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
            if (!first) { if (!e.Args.Contains(StartupTask.HiddenArg)) showMe.Set(); Shutdown(); return; }
            options = new AppOptions(AppOptions.DefaultFile);
            Draw(options.SoftwareDrawing);
            var hidden = e.Args.Contains(StartupTask.HiddenArg);
            var intro = hidden ? null : new Views.IntroWindow();
            MainWindow = null; // the intro is not the app's window: dialogs and the startup-failure check use the real one
            // The catalog and system detection load in the background while the intro plays, so its spinner keeps turning.
            var context = System.Threading.Tasks.Task.Run(() => CliContext.CreateDefault(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "catalog")));
            async void Open()
            {
                try
                {
                    try { await context; } catch { } // a failure surfaces below, through MainViewModel's load-error page
                    vm = new MainViewModel(() => context.GetAwaiter().GetResult(), localizer,
                        msg => ConfirmDialog.Ask(MainWindow, msg, T("Dialog.Yes"), T("Dialog.No")),
                        startSelfUpdate: StartSelfUpdate);
                    vm.Settings.Options = options;
                    vm.Settings.Startup = StartupTask.CreateDefault(System.Reflection.Assembly.GetExecutingAssembly().Location);
                    vm.Settings.SoftwareDrawingChanged = Draw;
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
