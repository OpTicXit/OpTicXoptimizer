using System;
using System.Globalization;
using System.IO;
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
            var settings = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OpTicXoptimizer", "language.txt");
            var localizer = new Localizer(settings, CultureInfo.CurrentUICulture);
            ApplyLanguage(localizer.Language);
            localizer.LanguageChanged += (s, a) => ApplyLanguage(localizer.Language);
            var vm = new MainViewModel(() => CliContext.CreateDefault(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "catalog")), localizer);
            new MainWindow { DataContext = vm }.Show();
        }

        void ApplyLanguage(string lang) =>
            Resources.MergedDictionaries[1] = new ResourceDictionary { Source = new Uri("Strings/Strings." + lang + ".xaml", UriKind.Relative) };
    }
}
