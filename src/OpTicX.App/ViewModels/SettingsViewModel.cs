using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Input;
using OpTicX.App.Infrastructure;

namespace OpTicX.App.ViewModels
{
    public class SettingsViewModel
    {
        readonly Localizer loc;
        readonly Func<string, bool> confirm;
        readonly Func<int> revertAll;
        readonly Action<string> log, tell;
        readonly Action refreshRows;
        readonly OperationRunner runner;

        public SettingsViewModel(Localizer localizer, Action<string> log, Func<bool> isAdmin, int windowsBuild,
                                 Func<string, bool> confirm, Func<int> revertAll, Action<string> tell, Action refreshRows, OperationRunner runner)
        {
            Localizer = localizer; loc = localizer; this.log = log; this.confirm = confirm; this.revertAll = revertAll;
            this.tell = tell; this.refreshRows = refreshRows; this.runner = runner;
            IsAdmin = isAdmin?.Invoke() ?? false;
            WindowsBuild = windowsBuild;
            SetLanguage = new RelayCommand(l => localizer.Language = (string)l);
            OpenLog = new RelayCommand(_ =>
            {
                var path = Path.Combine(DataFolder, "log.txt");
                try { if (File.Exists(path)) Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
                catch (Exception e) { log?.Invoke("error | open log | " + e.Message); }
            });
            RevertAll = new RelayCommand(_ => { var __ = RevertAllAsync(); }, _ => !runner.IsBusy);
            runner.PropertyChanged += (s, e) => CommandManager.InvalidateRequerySuggested();
        }

        public Localizer Localizer { get; }
        public UpdateViewModel Updates { get; set; }
        // Set by MainViewModel before the window binds; null when the catalog (and so the wallpaper store) did not load.
        public PersonalizationViewModel Personalization { get; set; }
        public bool HasPersonalization => Personalization != null;
        public string Version { get; } = Assembly.GetExecutingAssembly().GetName().Version.ToString();
        public bool IsAdmin { get; }
        public string AdminText => loc.Text(IsAdmin ? "Settings.AdminYes" : "Settings.AdminNo");
        public int WindowsBuild { get; }
        public string DataFolder { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "OpTicXoptimizer");
        public string UserFolder { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OpTicXoptimizer");
        public ICommand SetLanguage { get; }
        public ICommand ReplayGuide { get; set; }
        public ICommand OpenLog { get; }
        public ICommand RevertAll { get; }

        // Ask first; a "no" (or no confirm callback) touches nothing. Any failure is reported, never thrown.
        public async Task RevertAllAsync()
        {
            if (confirm == null || !confirm(loc.Text("Settings.RevertAllConfirm"))) return;
            int code = 1;
            try { await runner.RunAsync(() => code = revertAll()); }
            catch (Exception e) { log?.Invoke("error | revert all | " + e.Message); code = 1; }
            try { refreshRows?.Invoke(); } catch (Exception e) { log?.Invoke("error | refresh | " + e.Message); }
            tell?.Invoke(code == 0 ? "Settings.RevertAllDone" : "Settings.RevertAllFailed");
        }
    }
}
