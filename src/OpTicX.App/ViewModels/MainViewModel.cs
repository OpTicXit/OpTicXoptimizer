using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows.Input;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Engine;

namespace OpTicX.App.ViewModels
{
    public enum Page { Home, Catalog, Profiles, Power, Drivers, Overclock, Mouse, Settings }

    public class MainViewModel : ObservableObject
    {
        Page currentPage = Page.Home;
        CatalogViewModel catalog;
        HomeViewModel home;
        ProfilesViewModel profiles;
        PowerViewModel power;
        DriversViewModel drivers;
        OverclockViewModel overclock;
        MouseTestViewModel mouse;
        readonly OperationRunner runner = new OperationRunner();
        readonly Func<string, bool> confirm;

        public MainViewModel(Func<CliContext> loadContext, Localizer localizer, Func<string, bool> confirm = null)
        {
            this.confirm = confirm;
            Localizer = localizer;
            Settings = new SettingsViewModel(localizer, s => Context?.Log?.Invoke(s));
            var errors = new List<string>();
            try
            {
                Context = loadContext();
                errors.AddRange(CatalogValidator.Validate(Context.Catalog));
                if (Context.Catalog.Tweaks.Count == 0) errors.Add("catalog: no tweaks");
            }
            catch (Exception e) { errors.Add(e.Message); }
            LoadErrors = errors;
            IsLoaded = errors.Count == 0;
            Navigate = new RelayCommand(p => CurrentPage = (Page)p, p => IsLoaded);
        }

        public CliContext Context { get; }
        public Localizer Localizer { get; }
        public SettingsViewModel Settings { get; }
        public bool IsLoaded { get; }
        public IReadOnlyList<string> LoadErrors { get; }
        public ICommand Navigate { get; }

        public Page CurrentPage
        {
            get => currentPage;
            private set { if (Set(ref currentPage, value)) { if (value == Page.Home) home?.Refresh(); Raise(nameof(CurrentContent)); } }
        }

        // Catalog, Home and Profiles are built on first visit (they read system state) and share the catalog rows.
        CatalogViewModel Catalog => catalog ?? (catalog = new CatalogViewModel(Context, Localizer, runner, confirm));

        public object CurrentContent =>
            currentPage == Page.Settings ? Settings
            : currentPage == Page.Catalog && IsLoaded ? Catalog
            : currentPage == Page.Home && IsLoaded ? home ?? (home = new HomeViewModel(Catalog.Rows, Context.ProfileFile, Localizer, () => Navigate.Execute(Page.Profiles)))
            : currentPage == Page.Profiles && IsLoaded ? profiles ?? (profiles = new ProfilesViewModel(Catalog.Rows, Context, runner, Localizer))
            : currentPage == Page.Mouse && IsLoaded ? mouse ?? (mouse = new MouseTestViewModel(Localizer, s => Context?.Log?.Invoke(s)))
            : currentPage == Page.Power && IsLoaded && Context.PowerSettings != null ? power ?? (power = new PowerViewModel(Context.PowerSettings, Context.PowerNotes, Context, runner, Localizer))
            : currentPage == Page.Drivers && IsLoaded && Context.DriverStore != null && Context.DriverNotes != null && Context.DriverCleaner != null
                ? drivers ?? (drivers = new DriversViewModel(Context.DriverStore, Context.DriverNotes, Context.DriverCleaner, runner, Localizer, confirm))
            : currentPage == Page.Overclock && IsLoaded && Context.Hardware != null && Context.OverclockContent != null
                ? overclock ?? (overclock = new OverclockViewModel(Context, runner, Localizer, confirm, PowerStatus.OnBattery,
                    url => Process.Start(url), path => Process.Start(path), () => Navigate.Execute(Page.Power)))
            : null;
    }
}
