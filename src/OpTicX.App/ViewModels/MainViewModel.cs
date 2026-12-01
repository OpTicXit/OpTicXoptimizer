using System;
using System.Collections.Generic;
using System.Windows.Input;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Engine;

namespace OpTicX.App.ViewModels
{
    public enum Page { Home, Catalog, Profiles, Settings }

    public class MainViewModel : ObservableObject
    {
        Page currentPage = Page.Home;
        CatalogViewModel catalog;
        HomeViewModel home;

        public MainViewModel(Func<CliContext> loadContext, Localizer localizer)
        {
            Localizer = localizer;
            Settings = new SettingsViewModel(localizer);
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

        // The Profiles view-model arrives in a later task. Catalog and Home are built on first visit (they read system state) and share the catalog rows.
        CatalogViewModel Catalog => catalog ?? (catalog = new CatalogViewModel(Context, Localizer, new OperationRunner()));

        public object CurrentContent =>
            currentPage == Page.Settings ? Settings
            : currentPage == Page.Catalog && IsLoaded ? Catalog
            : currentPage == Page.Home && IsLoaded ? home ?? (home = new HomeViewModel(Catalog.Rows, Context.ProfileFile, Localizer, () => Navigate.Execute(Page.Profiles)))
            : null;
    }
}
