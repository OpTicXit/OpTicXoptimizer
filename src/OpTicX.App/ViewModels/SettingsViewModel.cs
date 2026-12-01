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
        public SettingsViewModel(Localizer localizer)
        {
            Localizer = localizer;
            SetLanguage = new RelayCommand(l => localizer.Language = (string)l);
            OpenLog = new RelayCommand(_ =>
            {
                var log = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "OpTicXoptimizer", "log.txt");
                if (File.Exists(log)) Process.Start(new ProcessStartInfo(log) { UseShellExecute = true });
            });
        }

        public Localizer Localizer { get; }
        public string Version { get; } = Assembly.GetExecutingAssembly().GetName().Version.ToString();
        public ICommand SetLanguage { get; }
        public ICommand OpenLog { get; }
    }
}
