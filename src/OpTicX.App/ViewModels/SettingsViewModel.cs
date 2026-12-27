using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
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
            Palettes = Infrastructure.Palettes.Ids.Select(id => new PaletteChoice(this, id)).ToArray();
            localizer.LanguageChanged += (s, e) => { foreach (var p in Palettes) p.Refresh(); };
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
        bool? autoUpdateOn;
        /// <summary>Only the installed app (admin-only folder) can register the SYSTEM task.</summary>
        public bool CanAutoUpdate => CanStartWithWindows;
        /// <summary>The app updates itself once a day without being opened. On by default once installed.</summary>
        public bool AutoUpdate
        {
            get
            {
                if (autoUpdateOn == null) try { autoUpdateOn = OpTicX.Engine.Install.StartupTask.AutoUpdateOn(); } catch (Exception e) { log?.Invoke("error | autoupdate | " + e.Message); autoUpdateOn = false; }
                return autoUpdateOn.Value;
            }
            set
            {
                try { OpTicX.Engine.Install.StartupTask.SetAutoUpdate(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location), "OpTicX.Cli.exe"), value); }
                catch (Exception e) { log?.Invoke("error | autoupdate | " + e.Message); tell?.Invoke("Settings.AutoUpdateFailed"); }
                autoUpdateOn = null; Raise(nameof(AutoUpdate)); // what Windows says now, not what was asked
            }
        }
        /// <summary>Set by the app: adds or takes away the start with Windows that puts options back.</summary>
        public Action<bool> KeepChanged { get; set; }
        public bool KeepOptions { get => Options.KeepOptions; set { Options.KeepOptions = value; Raise(nameof(KeepOptions)); KeepChanged?.Invoke(value); } }
        public bool CloseToTray { get => Options.CloseToTray; set { Options.CloseToTray = value; Raise(nameof(CloseToTray)); } }
        public bool RememberWindow { get => Options.RememberWindow; set { Options.RememberWindow = value; Raise(nameof(RememberWindow)); } }
        /// <summary>Set by the app: puts the new colours on right away.</summary>
        public Action LookChanged { get; set; }
        void Look(Action change) { change(); foreach (var n in new[] { nameof(ThemeDark), nameof(ThemeLight), nameof(ThemeNeon), nameof(ThemeSystem), nameof(Rainbow), nameof(Christmas) }) Raise(n); foreach (var p in Palettes) p.Refresh(); LookChanged?.Invoke(); }
        void PickTheme(string theme) { if (Options.Theme != theme) Look(() => Options.Theme = theme); }
        public bool ThemeDark { get => Options.Theme == "dark"; set { if (value) PickTheme("dark"); } }
        public bool ThemeLight { get => Options.Theme == "light"; set { if (value) PickTheme("light"); } }
        public bool ThemeNeon { get => Options.Theme == "neon"; set { if (value) PickTheme("neon"); } }
        public bool ThemeSystem { get => Options.Theme == "system"; set { if (value) PickTheme("system"); } }
        /// <summary>Every palette, painted as it looks over the theme in use.</summary>
        public IReadOnlyList<PaletteChoice> Palettes { get; }
        internal string CurrentPalette => Options.Palette;
        internal void PickPalette(string id) { if (CurrentPalette != id) Look(() => Options.Palette = id); }
        /// <summary>Snow, lights and drawings over the look and the palette in use; it changes neither.</summary>
        public bool Christmas { get => Options.Christmas; set { if (value != Options.Christmas) Look(() => Options.Christmas = value); } }
        /// <summary>Without hardware acceleration nothing moves; what was chosen comes back with it.</summary>
        public bool CanMove => !Options.SoftwareDrawing && !OpTicX.App.Controls.Motion.Software;
        public bool Rainbow { get => CanMove && Options.Rainbow; set => Look(() => Options.Rainbow = value); }
        public bool Animations { get => CanMove && Options.Animations; set { Options.Animations = value; OpTicX.App.Controls.Motion.AppEnabled = value; Raise(nameof(Animations)); LookChanged?.Invoke(); } }
        public bool Toasts { get => Options.Toasts; set { Options.Toasts = value; OpTicX.App.Controls.ToastHost.Muted = !value; Raise(nameof(Toasts)); } }
        // A new window comes with it: what was already moving in this one would go on.
        public bool SoftwareDrawing { get => Options.SoftwareDrawing; set { Options.SoftwareDrawing = value; SoftwareDrawingChanged?.Invoke(value); foreach (var n in new[] { nameof(SoftwareDrawing), nameof(CanMove), nameof(Animations), nameof(Rainbow) }) Raise(n); LookChanged?.Invoke(); } }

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
