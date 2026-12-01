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
    public class PowerViewModel : ObservableObject
    {
        readonly IPowerSettingsReader reader;
        readonly PowerNotes notes;
        readonly CliContext ctx;
        readonly OperationRunner runner;
        readonly Localizer loc;
        readonly ObservableCollection<PowerSettingRowViewModel> items = new ObservableCollection<PowerSettingRowViewModel>();
        readonly ListCollectionView view;
        readonly RelayCommand confirmRestore;
        string search = "";
        int pendingRestoreCount;
        bool nothingToRestore;
        bool showHidden = true, onlyOpTicX;
        IReadOnlyList<string> errors = new string[0];

        public PowerViewModel(IPowerSettingsReader reader, PowerNotes notes, CliContext ctx, OperationRunner runner, Localizer loc)
        {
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
            loc.LanguageChanged += (s, e) => { foreach (var r in items) r.OnLanguageChanged(); };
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

        public string Search { get => search; set { if (Set(ref search, value ?? "")) view.Refresh(); } }
        public bool ShowHidden { get => showHidden; set { if (Set(ref showHidden, value)) view.Refresh(); } }
        public bool OnlyOpTicX { get => onlyOpTicX; set { if (Set(ref onlyOpTicX, value)) view.Refresh(); } }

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
                items.Add(new PowerSettingRowViewModel(i, n, ctx, runner, loc, () => { if (!showHidden) view.Refresh(); }));
            }
            Errors = all;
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

        IEnumerable<string> SavedPowerKeys() =>
            ctx.Engine.SavedKeys(Scope.Machine, "power-setting:").Concat(ctx.Engine.SavedKeys(Scope.Machine, "power-attr:")).ToList();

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

        // Only well-formed keys with GUID parts become changes (the parts end up in powercfg arguments).
        IChange ChangeFor(string key)
        {
            var p = key.Split(':');
            Guid g;
            if (p.Length == 4 && p[0] == "power-setting" && Guid.TryParse(p[1], out g) && Guid.TryParse(p[2], out g) && (p[3] == "ac" || p[3] == "dc"))
                return new PowerSettingChange(new PowerSettingSpec { Subgroup = p[1], Setting = p[2], Mode = p[3] }, ctx.Commands);
            if (p.Length == 3 && p[0] == "power-attr" && Guid.TryParse(p[1], out g) && Guid.TryParse(p[2], out g))
                return new PowerAttributeChange(p[1], p[2], ctx.Registry);
            return null;
        }
    }
}
