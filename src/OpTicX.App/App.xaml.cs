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
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            MainViewModel vm = null;
            // Last resort for an elevated app: log, tell the user, keep running.
            DispatcherUnhandledException += (s, a) =>
            {
                vm?.Context?.Log?.Invoke("error | unhandled | " + a.Exception);
                MessageBox.Show(TryFindResource("App.UnexpectedError") as string ?? a.Exception.Message, "OpTicXoptimizer", MessageBoxButton.OK, MessageBoxImage.Warning);
                a.Handled = true;
            };
            var settings = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OpTicXoptimizer", "language.txt");
            var localizer = new Localizer(settings, CultureInfo.CurrentUICulture);
            ApplyLanguage(localizer.Language);
            localizer.LanguageChanged += (s, a) => ApplyLanguage(localizer.Language);
            if (e.Args.Contains("--uninstall")) { ShutdownMode = ShutdownMode.OnExplicitShutdown; RunUninstall(); Shutdown(); return; }
            localizer.Resource = k => TryFindResource(k) as string;
            vm = new MainViewModel(() => CliContext.CreateDefault(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "catalog")), localizer,
                msg => ConfirmDialog.Ask(MainWindow, msg, T("Dialog.Yes"), T("Dialog.No")),
                startSelfUpdate: StartSelfUpdate);
            new MainWindow { DataContext = vm }.Show();
            vm.OnStartupArgs(e.Args);
            var updates = vm.Updates;
            _ = System.Threading.Tasks.Task.Delay(3000).ContinueWith(_ => updates.CheckAsync(true), System.Threading.Tasks.TaskScheduler.FromCurrentSynchronizationContext());
        }

        // Runs the new version's CLI from a temp copy (it replaces the install folder), then closes the app.
        void StartSelfUpdate(string staging)
        {
            var temp = Path.Combine(Path.GetTempPath(), "OpTicX-update-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            foreach (var f in Directory.GetFiles(staging))
            {
                var name = Path.GetFileName(f);
                if (name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) || name.StartsWith("OpTicX.Cli.exe", StringComparison.OrdinalIgnoreCase))
                    File.Copy(f, Path.Combine(temp, name), true);
            }
            var args = "--self-update \"" + staging + "\" --wait " + System.Diagnostics.Process.GetCurrentProcess().Id;
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.Combine(temp, "OpTicX.Cli.exe"), args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = temp,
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
            Resources.MergedDictionaries[1] = new ResourceDictionary { Source = new Uri("Strings/Strings." + lang + ".xaml", UriKind.Relative) };
    }
}
