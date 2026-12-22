using System;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows.Data;
using System.Windows.Input;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Engine;

namespace OpTicX.App.ViewModels
{
    public enum CatalogFilter { All, Applied, NotApplied, New, HighRisk, RevertedByWindows, Error, Lab }

    // Id null = all profiles; LabelKey is a string-resource key the view resolves per language.
    public class ProfileOption
    {
        public string Id { get; set; }
        public string LabelKey { get; set; }
    }

    /// <summary>Entry of the category list. Id null = all of them.</summary>
    public class CategoryItem { public string Id { get; set; } public int Count { get; set; } }

    public class CatalogViewModel : ObservableObject
    {
        readonly ListCollectionView view;
        readonly CliContext ctx;
        string search = "";
        CatalogFilter filter;
        string profileFilter;
        string categoryFilter;

        public CatalogViewModel(CliContext ctx, Localizer loc, OperationRunner runner, Func<string, bool> confirm = null, IReadOnlyDictionary<string, TweakReading> readings = null)
        {
            Localizer = loc; this.ctx = ctx;
            ProfileOptions = new[] { new ProfileOption { LabelKey = "Cat.ProfileAll" } }
                .Concat(CatalogValidator.KnownProfiles.Select(p => new ProfileOption { Id = p, LabelKey = "Profile." + p })).ToList();
            Categories = ctx.Catalog.Tweaks.Select(t => t.Category).Where(c => c != null && c != HiddenCategory).Distinct().ToList();
            var switches = ctx.Catalog.Tweaks.Where(t => t.Type != "info" && t.Category != null && t.Category != HiddenCategory && t.Conditions?.Contains("undo-only") != true).ToList();
            CategoryItems = new[] { new CategoryItem { Count = switches.Count } }.Concat(Categories.Select(c => new CategoryItem { Id = c, Count = switches.Count(t => t.Category == c) })).ToList();
            Rows = new ObservableCollection<TweakRowViewModel>(ctx.Catalog.Tweaks.Select(t => new TweakRowViewModel(t, ctx, loc, runner, confirm, readings != null && readings.TryGetValue(t.Id ?? "", out var r) ? r : null)));
            view = new ListCollectionView(Rows) { Filter = Matches };
            view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(TweakRowViewModel.Category)));
            view.SortDescriptions.Add(new SortDescription(nameof(TweakRowViewModel.Category), ListSortDirection.Ascending));
            view.SortDescriptions.Add(new SortDescription(nameof(TweakRowViewModel.Name), ListSortDirection.Ascending));
            foreach (var r in Rows)
                r.PropertyChanged += (s, e) => { if (e.PropertyName == nameof(TweakRowViewModel.Status) && (r.IsRetired || filter != CatalogFilter.All && filter != CatalogFilter.HighRisk && filter != CatalogFilter.New && filter != CatalogFilter.Lab)) view.Refresh(); };
            // Turning one on undoes the others of its group: read those again, once the row itself has finished.
            foreach (var r in Rows.Where(r => r.Tweak.Exclusive != null))
                r.Changed += () => Refreshing = ReadAsync(Rows.Where(o => o != r && o.Tweak.Exclusive == r.Tweak.Exclusive).ToList());
            loc.LanguageChanged += (s, e) => view.Refresh();
            // Re-detects every row; skipped while an operation runs so it never reads mid-write.
            // Drops the cached appx/Defender listings first so changes made outside the app show up.
            RefreshAll = new RelayCommand(_ => { if (runner.IsBusy) return; PowerShellCache.Clear(ctx.Commands); Refreshing = ReadAsync(Rows); });
            SetFilter = new RelayCommand(f => Filter = (CatalogFilter)f);
            // Clicking the active category again clears it.
            SetCategory = new RelayCommand(c => CategoryFilter = (string)c == categoryFilter ? null : (string)c);
            SetLanguage = new RelayCommand(l => loc.Language = (string)l);
        }

        /// <summary>The last re-reading of rows, so tests can wait for it.</summary>
        public Task Refreshing { get; private set; } = Task.CompletedTask;
        /// <summary>Rows have been read again: totals made from them are out of date.</summary>
        public event Action Refreshed;

        // Off the window's thread: 200 options take about a second, some start programs. A row that changed meanwhile keeps its newer state.
        async Task ReadAsync(IReadOnlyCollection<TweakRowViewModel> rows)
        {
            var asked = TweakRowViewModel.Now();
            var only = new HashSet<OpTicX.Engine.Catalog.TweakDefinition>(rows.Select(r => r.Tweak));
            var read = await Task.Run(() => ReadAll(ctx, only: only));
            foreach (var r in rows) if (read.TryGetValue(r.Tweak.Id ?? "", out var x)) r.Show(x, asked); else r.Refresh();
            view.Refresh();
            Refreshed?.Invoke();
        }

        /// <summary>The state of every option, for the first view: the app reads it while the intro plays. It takes seconds, some of them start PowerShell.
        /// A few at a time: one by one it adds up, all at once would stall a game that is running.</summary>
        public static IReadOnlyDictionary<string, TweakReading> ReadAll(CliContext ctx, Func<OpTicX.Engine.Catalog.TweakDefinition, TweakReading> read = null, ICollection<OpTicX.Engine.Catalog.TweakDefinition> only = null)
        {
            var all = new ConcurrentDictionary<string, TweakReading>();
            // Options that wait for the same PowerShell listing: one of each starts it, the rest come last, when the answer is there.
            // Waiting together they held every place while the quick ones queued behind them.
            string Listing(OpTicX.Engine.Catalog.TweakDefinition t) => t.Changes == null ? null : t.Changes.Select(c => c.Appx != null ? "appx" : c.DefenderExclusion != null ? "defender" : c.TcpGlobal != null ? "tcp" : c.Mmagent != null ? "memory" : null).FirstOrDefault(x => x != null);
            var asked = new HashSet<string>();
            var mixed = ctx.Catalog.Tweaks.Where(t => t.Id != null && (only == null || only.Contains(t))).GroupBy(t => t.Category).SelectMany(g => g.Select((t, i) => (t, i))).OrderBy(x => x.i).Select(x => x.t)
                .Select(t => (t, wait: Listing(t))).Select(x => (x.t, turn: x.wait == null ? 1 : asked.Add(x.wait) ? 0 : 2)).ToList().OrderBy(x => x.turn).Select(x => x.t);
            // Many options ask Windows the same (the power plan, the boot settings): one answer serves them all.
            using ((ctx.Commands as OpTicX.Engine.SystemAccess.BatchRunner)?.Batch())
                Parallel.ForEach(Partitioner.Create(mixed, EnumerablePartitionerOptions.NoBuffering),
                    new ParallelOptions { MaxDegreeOfParallelism = Memory.Little ? 2 : 4 }, t => all[t.Id] = (read ?? (x => TweakRowViewModel.Read(ctx, x)))(t));
            return all;
        }

        public Localizer Localizer { get; }
        public ObservableCollection<TweakRowViewModel> Rows { get; }
        public ICollectionView View => view;
        public System.Collections.Generic.IReadOnlyList<ProfileOption> ProfileOptions { get; }
        public ProfileOption SelectedProfile
        {
            get => ProfileOptions.First(o => o.Id == profileFilter);
            set => ProfileFilter = value?.Id;
        }
        // DNS providers are picked one at a time on the Network page; two on at once would fight over the same servers.
        public const string HiddenCategory = "dns";
        public const string NewVersion = "0.9.15";
        /// <summary>Opens another page: set by the window, used by the cards that have their own setup page.</summary>
        public ICommand Go { get; set; }
        public ICommand RefreshAll { get; }
        public ICommand SetFilter { get; }
        public ICommand SetLanguage { get; }
        public ICommand SetCategory { get; }
        public System.Collections.Generic.IReadOnlyList<string> Categories { get; }
        public System.Collections.Generic.IReadOnlyList<CategoryItem> CategoryItems { get; }

        // Segoe MDL2 Assets glyph per catalog category; a generic tag for unknown ones.
        public static string CategoryIcon(string category)
        {
            switch (category)
            {
                case "apps": return "";
                case "gaming": return "";
                case "input": return "";
                case "network": return "";
                case "power": return "";
                case "privacy": return "";
                case "security": return "";
                case "services": return "";
                case "system": return "";
                default: return "";
            }
        }

        public string Search { get => search; set { if (Set(ref search, value ?? "")) view.Refresh(); } }
        public CatalogFilter Filter { get => filter; set { if (Set(ref filter, value)) view.Refresh(); } }
        // Category id, or null for all categories.
        public string CategoryFilter { get => categoryFilter; set { if (Set(ref categoryFilter, value)) view.Refresh(); } }
        // Profile id, or null for all profiles.
        public string ProfileFilter { get => profileFilter; set { if (Set(ref profileFilter, value)) { Raise(nameof(SelectedProfile)); view.Refresh(); } } }

        bool Matches(object o)
        {
            var r = (TweakRowViewModel)o;
            if (r.Category == HiddenCategory) return false;
            if (r.IsInfo) return false; // things to read have their own page
            if (r.IsRetired && !r.IsOn) return false;
            if (search.Length > 0 && r.Name.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0
                && r.Does.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0) return false;
            if (filter == CatalogFilter.Applied && !r.IsOn) return false;
            if (filter == CatalogFilter.NotApplied && r.Status != RowStatus.NotApplied) return false;
            if (filter == CatalogFilter.RevertedByWindows && r.Status != RowStatus.RevertedByWindows) return false;
            if (filter == CatalogFilter.Error && r.Status != RowStatus.Error) return false;
            if (filter == CatalogFilter.New && !r.IsNew) return false;
            if (filter == CatalogFilter.Lab && !r.IsExperimental) return false;
            if (filter == CatalogFilter.HighRisk && r.Risk != "high") return false;
            if (categoryFilter != null && r.Category != categoryFilter) return false;
            return profileFilter == null || (r.Tweak.Profiles != null && r.Tweak.Profiles.Contains(profileFilter));
        }
    }
}
