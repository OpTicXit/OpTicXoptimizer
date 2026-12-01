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
            private set { if (Set(ref currentPage, value)) Raise(nameof(CurrentContent)); }
        }

        // Home and Profiles view-models arrive in later tasks. The catalog is built on first visit (it reads system state).
        public object CurrentContent =>
            currentPage == Page.Settings ? Settings
            : currentPage == Page.Catalog && IsLoaded ? catalog ?? (catalog = new CatalogViewModel(Context, Localizer, new OperationRunner()))
            : null;
    }
}
