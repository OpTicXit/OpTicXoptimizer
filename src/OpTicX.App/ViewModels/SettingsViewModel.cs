using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Input;
using OpTicX.App.Infrastructure;

namespace OpTicX.App.ViewModels
{
    public class SettingsViewModel : ObservableObject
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
        /// <summary>The app sets the real ones; without them the switches hold only until it closes.</summary>
        public AppOptions Options { get; set; } = new AppOptions(null);
        public OpTicX.Engine.Install.IStartupTask Startup { get; set; }
        /// <summary>Changes how the app draws right away.</summary>
        public Action<bool> SoftwareDrawingChanged { get; set; }
        public ICommand OpenGraphics { get; set; }

        bool? startupOn;
        public bool CanStartWithWindows { get { try { return Startup?.Available == true; } catch (Exception) { return false; } } }
        public bool StartWithWindows
        {
            get
            {
                if (startupOn == null) try { startupOn = CanStartWithWindows && Startup.IsOn; } catch (Exception e) { log?.Invoke("error | startup | " + e.Message); startupOn = false; }
                return startupOn.Value;
            }
            set
            {
                try { Startup.Set(value); }
                catch (Exception e) { log?.Invoke("error | startup | " + e.Message); tell?.Invoke("Settings.StartupFailed"); }
                startupOn = null; Raise(nameof(StartWithWindows)); // what Windows says now, not what was asked
            }
        }
        public bool CloseToTray { get => Options.CloseToTray; set { Options.CloseToTray = value; Raise(nameof(CloseToTray)); } }
        public bool RememberWindow { get => Options.RememberWindow; set { Options.RememberWindow = value; Raise(nameof(RememberWindow)); } }
        // The look is read once at start: changing it asks for a restart.
        string startTheme; bool? startRainbow;
        void Look(Action change) { if (startTheme == null) { startTheme = Options.Theme; startRainbow = Options.Rainbow; } change(); foreach (var n in new[] { nameof(ThemeDark), nameof(ThemeLight), nameof(ThemeSystem), nameof(Rainbow), nameof(NeedsRestart) }) Raise(n); }
        public bool ThemeDark { get => Options.Theme == "dark"; set { if (value) Look(() => Options.Theme = "dark"); } }
        public bool ThemeLight { get => Options.Theme == "light"; set { if (value) Look(() => Options.Theme = "light"); } }
        public bool ThemeSystem { get => Options.Theme == "system"; set { if (value) Look(() => Options.Theme = "system"); } }
        public bool Rainbow { get => Options.Rainbow; set => Look(() => Options.Rainbow = value); }
        public bool NeedsRestart => startTheme != null && (startTheme != Options.Theme || startRainbow != Options.Rainbow);
        /// <summary>Set by the app: starts a new copy with the new look.</summary>
        public ICommand RestartApp { get; set; }
        public bool Animations { get => Options.Animations; set { Options.Animations = value; OpTicX.App.Controls.Motion.AppEnabled = value; Raise(nameof(Animations)); } }
        public bool Toasts { get => Options.Toasts; set { Options.Toasts = value; OpTicX.App.Controls.ToastHost.Muted = !value; Raise(nameof(Toasts)); } }
        public bool SoftwareDrawing { get => Options.SoftwareDrawing; set { Options.SoftwareDrawing = value; SoftwareDrawingChanged?.Invoke(value); Raise(nameof(SoftwareDrawing)); } }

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
