using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Data;
using System.Windows.Input;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Engine;
using OpTicX.Engine.Power;

namespace OpTicX.App.ViewModels
{
    public class PowerGroup
    {
        public string TitleKey { get; set; }
        public string Title { get; set; }
        public IReadOnlyList<PowerSettingRowViewModel> Rows { get; set; }
    }

    public class PowerViewModel : ObservableObject
    {
        readonly IPowerSettingsReader reader;
        readonly PowerNotes notes;
        readonly CliContext ctx;
        readonly OperationRunner runner;
        readonly Localizer loc;
        readonly Func<bool> onBattery;
        static readonly string[][] KnownGroups =
        {
            new[] { "sleep", "238c9fa8-0aad-41ed-83f4-97be242c8f20" },
            new[] { "processor", "54533251-82be-4824-96c1-47b60b740d00" },
            new[] { "display", "7516b95f-f776-4464-8c53-06167f40cc99" },
            new[] { "saving", "de830923-a562-41af-a086-e3a2c6bad2da" },
        };
        readonly ObservableCollection<PowerSettingRowViewModel> items = new ObservableCollection<PowerSettingRowViewModel>();
        readonly ListCollectionView view;
        readonly RelayCommand confirmRestore;
        string search = "";
        int pendingRestoreCount;
        bool nothingToRestore;
        bool showHidden = true, onlyOpTicX;
        IReadOnlyList<string> errors = new string[0];

        public PowerViewModel(IPowerSettingsReader reader, PowerNotes notes, CliContext ctx, OperationRunner runner, Localizer loc, Func<bool> onBattery = null)
        {
            this.onBattery = onBattery ?? PowerStatus.OnBattery;
            this.reader = reader; this.notes = notes; this.ctx = ctx; this.runner = runner; this.loc = loc;
            view = new ListCollectionView(items) { Filter = Matches };
            view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(PowerSettingRowViewModel.Subgroup)));
            view.SortDescriptions.Add(new SortDescription(nameof(PowerSettingRowViewModel.Subgroup), ListSortDirection.Ascending));
            view.SortDescriptions.Add(new SortDescription(nameof(PowerSettingRowViewModel.Name), ListSortDirection.Ascending));
            var reload = new RelayCommand(_ => { var __ = ReloadAsync(null); }, _ => !runner.IsBusy);
            var restore = new RelayCommand(_ => { var __ = AskRestoreAllAsync(); }, _ => !runner.IsBusy);
            confirmRestore = new RelayCommand(_ => { PendingRestoreCount = 0; var __ = RestoreAllAsync(); }, _ => pendingRestoreCount > 0 && !runner.IsBusy);
            Reload = reload; RestoreAll = restore;
            CancelRestore = new RelayCommand(_ => PendingRestoreCount = 0);
            // Only the current rows hear about these, so rows dropped by a reload can be collected.
            runner.PropertyChanged += (s, e) =>
            {
                reload.RaiseCanExecuteChanged(); restore.RaiseCanExecuteChanged(); confirmRestore.RaiseCanExecuteChanged();
                foreach (var r in items) r.OnRunnerBusyChanged();
            };
            loc.LanguageChanged += (s, e) => { foreach (var r in items) r.OnLanguageChanged(); Raise(nameof(Groups)); Raise(nameof(PowerSourceText)); };
            if (!runner.IsBusy) { var started = ReloadAsync(null); }
            else
            {
                // The page was opened while another operation ran: load once, as soon as the runner is free.
                PropertyChangedEventHandler loadWhenIdle = null;
                loadWhenIdle = (s, e) => { if (runner.IsBusy) return; runner.PropertyChanged -= loadWhenIdle; var __ = ReloadAsync(null); };
                runner.PropertyChanged += loadWhenIdle;
            }
        }

        public ICollectionView Rows => view;

        // Visible rows by power subgroup (sleep, processor, display, saving); any other subgroup goes to "other", never dropped.
        public IReadOnlyList<PowerGroup> Groups =>
            new[] { "sleep", "processor", "display", "saving", "other" }
                .Select(k => new PowerGroup { TitleKey = "Power.Group." + k, Title = loc.Text("Power.Group." + k), Rows = items.Where(r => Matches(r) && GroupOf(r) == k).OrderBy(r => r.Name).ToList() })
                .Where(g => g.Rows.Count > 0).ToList();

        static string GroupOf(PowerSettingRowViewModel r)
        {
            var g = KnownGroups.FirstOrDefault(k => string.Equals(k[1], r.Info.SubgroupGuid, StringComparison.OrdinalIgnoreCase));
            return g == null ? "other" : g[0];
        }

        public string PowerSourceText => loc.Text(onBattery() ? "Power.Source.Battery" : "Power.Source.Ac");
        public IReadOnlyList<string> Errors { get => errors; private set { if (Set(ref errors, value)) Raise(nameof(HasErrors)); } }
        public bool HasErrors => errors.Count > 0;
        public ICommand Reload { get; }
        public ICommand RestoreAll { get; }
        public ICommand ConfirmRestore => confirmRestore;
        public ICommand CancelRestore { get; }
        // Saved power originals "Restaurar todo" would revert; > 0 shows the confirmation.
        public int PendingRestoreCount
        {
            get => pendingRestoreCount;
            private set { if (Set(ref pendingRestoreCount, value)) { Raise(nameof(ShowRestoreConfirm)); confirmRestore.RaiseCanExecuteChanged(); } }
        }
        public bool ShowRestoreConfirm => pendingRestoreCount > 0;
        public bool NothingToRestore { get => nothingToRestore; private set => Set(ref nothingToRestore, value); }

        public string Search { get => search; set { if (Set(ref search, value ?? "")) { view.Refresh(); Raise(nameof(Groups)); } } }
        public bool ShowHidden { get => showHidden; set { if (Set(ref showHidden, value)) { view.Refresh(); Raise(nameof(Groups)); } } }
        public bool OnlyOpTicX { get => onlyOpTicX; set { if (Set(ref onlyOpTicX, value)) { view.Refresh(); Raise(nameof(Groups)); } } }

        bool Matches(object o)
        {
            var r = (PowerSettingRowViewModel)o;
            if (!showHidden && r.Hidden) return false;
            if (onlyOpTicX && !r.HasNote) return false;
            return search.Length == 0
                || r.Name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0
                || r.Description.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // Reads off the UI thread (through the runner), then rebuilds the rows here.
        async Task ReloadAsync(IEnumerable<string> extraErrors)
        {
            if (runner.IsBusy) return;
            IReadOnlyList<PowerSettingInfo> list = null;
            IReadOnlyList<string> errs = null;
            try { await runner.RunAsync(() => { list = reader.ReadAll(out errs); }); }
            catch (Exception e) { ctx.Log?.Invoke("error | power read | " + e.Message); errs = new[] { e.Message }; }
            var all = new List<string>(errs ?? new string[0]);
            if (extraErrors != null) all.AddRange(extraErrors);
            items.Clear();
            foreach (var i in list ?? new PowerSettingInfo[0])
            {
                PowerNote n = null;
                if (notes != null) notes.TryGet(i.SettingGuid, out n);
                items.Add(new PowerSettingRowViewModel(i, n, ctx, runner, loc, () => { if (!showHidden) { view.Refresh(); Raise(nameof(Groups)); } }));
            }
            Errors = all;
            Raise(nameof(Groups)); Raise(nameof(PowerSourceText));
        }

        // First step of "Restaurar todo": count what would be reverted (it includes changes a profile made) and ask.
        async Task AskRestoreAllAsync()
        {
            if (runner.IsBusy) return;
            var count = 0;
            try { await runner.RunAsync(() => { count = SavedPowerKeys().Count(k => ChangeFor(k) != null); }); }
            catch (Exception e)
            {
                ctx.Log?.Invoke("error | power restore | " + e.Message);
                Errors = Errors.Concat(new[] { e.Message }).ToList();
                return;
            }
            NothingToRestore = count == 0;
            PendingRestoreCount = count;
        }

        IEnumerable<string> SavedPowerKeys() => PowerBackupKeys.Saved(ctx.Engine);

        IChange ChangeFor(string key) => PowerBackupKeys.ChangeFor(key, ctx.Commands, ctx.Registry);

        async Task RestoreAllAsync()
        {
            if (runner.IsBusy) return;
            var failures = new List<string>();
            try
            {
                await runner.RunAsync(() =>
                {
                    foreach (var key in SavedPowerKeys())
                    {
                        var change = ChangeFor(key);
                        if (change == null) continue;
                        try { ctx.Engine.RevertValue(change, "power-screen"); }
                        catch (Exception e) { failures.Add(key + ": " + e.Message); }
                    }
                });
            }
            catch (Exception e) { failures.Add(e.Message); }
            foreach (var f in failures) ctx.Log?.Invoke("error | power restore | " + f);
            await ReloadAsync(failures);
        }
    }
}
