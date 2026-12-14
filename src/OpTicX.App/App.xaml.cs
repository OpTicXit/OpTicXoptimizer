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

        protected override void OnExit(ExitEventArgs e) { vm?.EndLive(); base.OnExit(e); }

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
                if (ShutdownMode != ShutdownMode.OnExplicitShutdown && !(MainWindow?.IsVisible ?? false)) Shutdown(1);
            };
            var settings = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OpTicXoptimizer", "language.txt");
            var localizer = new Localizer(settings, CultureInfo.CurrentUICulture);
            ApplyLanguage(localizer.Language);
            localizer.LanguageChanged += (s, a) => ApplyLanguage(localizer.Language);
            if (e.Args.Contains("--uninstall")) { ShutdownMode = ShutdownMode.OnExplicitShutdown; RunUninstall(); Shutdown(); return; }
            localizer.Resource = k => TryFindResource(k) as string;
            var intro = new Views.IntroWindow();
            MainWindow = null; // the intro is not the app's window: dialogs and the startup-failure check use the real one
            // The catalog and system detection load in the background while the intro plays, so its spinner keeps turning.
            var context = System.Threading.Tasks.Task.Run(() => CliContext.CreateDefault(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "catalog")));
            intro.Finished += async (s, a) =>
            {
                try
                {
                    try { await context; } catch { } // a failure surfaces below, through MainViewModel's load-error page
                    vm = new MainViewModel(() => context.GetAwaiter().GetResult(), localizer,
                        msg => ConfirmDialog.Ask(MainWindow, msg, T("Dialog.Yes"), T("Dialog.No")),
                        startSelfUpdate: StartSelfUpdate);
                    new MainWindow { DataContext = vm }.Show();
                    if (await vm.RunImportantUpdateAsync()) return; // Windows restarts in a few seconds
                    vm.OnStartupArgs(e.Args);
                    var updates = vm.Updates;
                    _ = System.Threading.Tasks.Task.Delay(3000).ContinueWith(_ => updates.CheckAsync(true), System.Threading.Tasks.TaskScheduler.FromCurrentSynchronizationContext());
                }
                finally { intro.FadeOutAndClose(); }
            };
            intro.Show();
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
                    try { Installer.CreateDefault().Uninstall(); }
                    catch (Exception ex) { log("error | uninstall | " + ex); throw; }
                },
                k => MessageBox.Show(T(k), "OpTicXoptimizer", MessageBoxButton.OK, k == "Uninstall.Done" ? MessageBoxImage.Information : MessageBoxImage.Warning));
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
