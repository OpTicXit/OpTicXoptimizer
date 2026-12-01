using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows.Input;
using OpTicX.App.Infrastructure;

namespace OpTicX.App.ViewModels
{
    public class SettingsViewModel
    {
        public SettingsViewModel(Localizer localizer, Action<string> log = null)
        {
            Localizer = localizer;
            SetLanguage = new RelayCommand(l => localizer.Language = (string)l);
            OpenLog = new RelayCommand(_ =>
            {
                var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "OpTicXoptimizer", "log.txt");
                try { if (File.Exists(path)) Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
                catch (Exception e) { log?.Invoke("error | open log | " + e.Message); }
            });
        }

        public Localizer Localizer { get; }
        public string Version { get; } = Assembly.GetExecutingAssembly().GetName().Version.ToString();
        public ICommand SetLanguage { get; }
        public ICommand OpenLog { get; }
    }
}
