using System;
using System.Linq;
using System.Globalization;
using System.IO;
using OpTicX.Engine.Install;
using System.Windows;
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
            if (e.Args.Contains("--uninstall")) { RunUninstall(); Shutdown(); return; }
            localizer.Resource = k => TryFindResource(k) as string;
            vm = new MainViewModel(() => CliContext.CreateDefault(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "catalog")), localizer,
                msg => MessageBox.Show(msg, "OpTicXoptimizer", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes);
            new MainWindow { DataContext = vm }.Show();
        }

        void RunUninstall()
        {
            Action<string> log = m => { try { CliContext.CreateDefault(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "catalog")).Log?.Invoke(m); } catch { } };
            string T(string k) => TryFindResource(k) as string ?? k;
            UninstallFlow.Run(
                () =>
                {
                    var r = MessageBox.Show(T("Uninstall.Ask"), "OpTicXoptimizer", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
                    return r == MessageBoxResult.Yes ? UninstallChoice.RevertAndUninstall : r == MessageBoxResult.No ? UninstallChoice.UninstallOnly : UninstallChoice.Cancel;
                },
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
