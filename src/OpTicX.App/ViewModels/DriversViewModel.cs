using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Drivers;

namespace OpTicX.App.ViewModels
{
    public class DriversViewModel : ObservableObject
    {
        readonly DriverStoreReader reader;
        readonly DriverNotes notes;
        readonly DriverCleaner cleaner;
        readonly OperationRunner runner;
        readonly Localizer loc;
        readonly Func<string, bool> confirm;
        readonly ObservableCollection<DriverRowViewModel> items = new ObservableCollection<DriverRowViewModel>();
        readonly ListCollectionView view;
        readonly RelayCommand deleteMarked, restore, deleteBackup;
        string search = "", summary = "", progressText = "", loadError = "";
        bool onlyOldAndUnused, isLoading;
        int markedCount;

        public DriversViewModel(DriverStoreReader reader, DriverNotes notes, DriverCleaner cleaner, OperationRunner runner, Localizer loc, Func<string, bool> confirm)
        {
            this.reader = reader; this.notes = notes; this.cleaner = cleaner; this.runner = runner; this.loc = loc; this.confirm = confirm;
            view = new ListCollectionView(items) { Filter = Matches };
            view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(DriverRowViewModel.GroupName)));
            view.SortDescriptions.Add(new SortDescription(nameof(DriverRowViewModel.GroupName), ListSortDirection.Ascending));
            view.SortDescriptions.Add(new SortDescription(nameof(DriverRowViewModel.Name), ListSortDirection.Ascending));
            var reload = new RelayCommand(_ => { var __ = ReloadAsync(); }, _ => !runner.IsBusy);
            deleteMarked = new RelayCommand(_ => { var __ = DeleteMarkedAsync(); }, _ => markedCount > 0 && !runner.IsBusy);
            restore = new RelayCommand(p => { var __ = RestoreAsync((DriverBackupRowViewModel)p); }, p => p is DriverBackupRowViewModel && !runner.IsBusy);
            deleteBackup = new RelayCommand(p => { var __ = DeleteBackupAsync((DriverBackupRowViewModel)p); }, p => p is DriverBackupRowViewModel && !runner.IsBusy);
            Reload = reload; DeleteMarked = deleteMarked; Restore = restore; DeleteBackup = deleteBackup;
            // Only the rows the filter shows: "Solo viejos y sin uso" + Marcar todos = every removable old/unused driver.
            MarkAll = new RelayCommand(_ => { foreach (var r in view.Cast<DriverRowViewModel>().Where(r => r.CanMark).ToList()) r.IsMarked = true; });
            ClearMarks = new RelayCommand(_ => { foreach (var r in items.Where(r => r.IsMarked).ToList()) r.IsMarked = false; });
            runner.PropertyChanged += (s, e) =>
            {
                reload.RaiseCanExecuteChanged(); deleteMarked.RaiseCanExecuteChanged(); restore.RaiseCanExecuteChanged(); deleteBackup.RaiseCanExecuteChanged();
            };
            loc.LanguageChanged += (s, e) =>
            {
                foreach (var r in items) r.OnLanguageChanged();
                foreach (var b in Backups) b.OnLanguageChanged();
                Raise(nameof(DeleteMarkedText));
                view.Refresh(); // groups and sort order depend on the language
            };
            if (!runner.IsBusy) { var started = ReloadAsync(); }
            else
            {
                // Opened while another operation ran: load once, as soon as the runner is free.
                PropertyChangedEventHandler loadWhenIdle = null;
                loadWhenIdle = (s, e) => { if (runner.IsBusy) return; runner.PropertyChanged -= loadWhenIdle; var __ = ReloadAsync(); };
                runner.PropertyChanged += loadWhenIdle;
            }
        }

        public ICollectionView Rows => view;
        public IReadOnlyDictionary<DriverStatus, int> CountsByStatus { get; private set; } = CountsOf(new DriverRowViewModel[0]);
        public int InUseCount => CountsByStatus[DriverStatus.InUse];
        public int WindowsCount => CountsByStatus[DriverStatus.Windows];
        public int OldVersionCount => CountsByStatus[DriverStatus.OldVersion];
        public int UnusedCount => CountsByStatus[DriverStatus.Unused];

        static IReadOnlyDictionary<DriverStatus, int> CountsOf(IEnumerable<DriverRowViewModel> rows) =>
            Enum.GetValues(typeof(DriverStatus)).Cast<DriverStatus>().ToDictionary(s => s, s => rows.Count(r => r.Entry.Status == s));
        public ObservableCollection<DriverBackupRowViewModel> Backups { get; } = new ObservableCollection<DriverBackupRowViewModel>();
        public ICommand Reload { get; }
        public ICommand DeleteMarked { get; }
        public ICommand Restore { get; }
        public ICommand DeleteBackup { get; }
        public ICommand MarkAll { get; }
        public ICommand ClearMarks { get; }

        public string Search { get => search; set { if (Set(ref search, value ?? "")) view.Refresh(); } }
        public bool OnlyOldAndUnused { get => onlyOldAndUnused; set { if (Set(ref onlyOldAndUnused, value)) view.Refresh(); } }
        public int MarkedCount { get => markedCount; private set { if (Set(ref markedCount, value)) { Raise(nameof(DeleteMarkedText)); deleteMarked.RaiseCanExecuteChanged(); } } }
        public string DeleteMarkedText => string.Format(loc.Text("Drivers.DeleteMarked"), markedCount);
        public string Summary { get => summary; private set => Set(ref summary, value); }
        public string ProgressText { get => progressText; private set => Set(ref progressText, value); }
        public string LoadError { get => loadError; private set => Set(ref loadError, value); }
        public bool IsLoading { get => isLoading; private set => Set(ref isLoading, value); }

        bool Matches(object o)
        {
            var r = (DriverRowViewModel)o;
            if (onlyOldAndUnused && r.Entry.Status != DriverStatus.OldVersion && r.Entry.Status != DriverStatus.Unused) return false;
            return search.Length == 0
                || r.Name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0
                || r.Provider.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        void OnMarkedChanged() => MarkedCount = items.Count(r => r.IsMarked);

        // Reads off the UI thread (through the runner), then rebuilds rows and backups here.
        // A failure keeps the previous rows and is shown in LoadError, never over a delete/restore result in Summary.
        async Task ReloadAsync()
        {
            if (runner.IsBusy) return;
            List<Func<DriverRowViewModel>> made = null;
            IReadOnlyList<DriverBackup> backups = null;
            IsLoading = true;
            try
            {
                // Reading and the notes lookup (regex per row) run in the background; only the view models are made here.
                await runner.RunAsync(() =>
                {
                    var classNames = reader.ReadClassNames();
                    var entries = DriverClassifier.Classify(reader.ReadPackages(), reader.ReadDevices(), new HashSet<Guid>(classNames.Keys));
                    made = new List<Func<DriverRowViewModel>>();
                    foreach (var e in entries)
                    {
                        var key = DriverTypeKey.For(e.ClassGuid, e.Name);
                        string winName;
                        classNames.TryGetValue(e.ClassGuid, out winName);
                        var match = notes.Find(e.Provider, key);
                        var classNote = notes.ClassNote(key);
                        var vendorNote = notes.VendorNote(e.Provider);
                        var cmp = DriverVersionCompare.Compare(e, entries);
                        made.Add(() => new DriverRowViewModel(e, match, classNote, vendorNote, winName, loc, OnMarkedChanged, cmp));
                    }
                    backups = cleaner.ListBackups();
                });
                if (made == null) throw new InvalidOperationException("driver read did not run");
                var rows = made.Select(f => f()).ToList();
                var backupRows = (backups ?? new DriverBackup[0]).OrderByDescending(b => b.BackupDate).Select(b => new DriverBackupRowViewModel(b, loc)).ToList();
                items.Clear();
                foreach (var r in rows) items.Add(r);
                Backups.Clear();
                foreach (var b in backupRows) Backups.Add(b);
                OnMarkedChanged();
                CountsByStatus = CountsOf(rows);
                foreach (var n in new[] { nameof(CountsByStatus), nameof(InUseCount), nameof(WindowsCount), nameof(OldVersionCount), nameof(UnusedCount) }) Raise(n);
                LoadError = "";
            }
            catch (Exception e) { LoadError = e.Message; }
            finally { IsLoading = false; }
        }

        // Ask first; no confirm callback or a "no" means nothing is touched.
        async Task DeleteMarkedAsync()
        {
            if (runner.IsBusy) return;
            var marked = items.Where(r => r.IsMarked && r.Entry.CanMark).ToList();
            if (marked.Count == 0) return;
            if (confirm == null || !confirm(loc.Text("Drivers.ConfirmDelete") + "\r\n\r\n" + string.Join("\r\n", marked.Select(r => r.Name)))) return;

            var names = new Dictionary<Guid, string>();
            foreach (var r in marked) if (!names.ContainsKey(r.Entry.ClassGuid)) names[r.Entry.ClassGuid] = r.GroupName;
            var entries = marked.Select(r => r.Entry).ToList();
            DriverRemovalResult result = null;
            string error = null;
            ProgressText = loc.Text("Drivers.CreatingRestorePoint"); // the restore point comes first and can take a while
            try
            {
                await runner.RunAsync(() => result = cleaner.Remove(entries, g => { string n; return names.TryGetValue(g, out n) ? n : null; }, ShowProgress));
            }
            catch (Exception e) { error = e.Message; }
            ProgressText = "";
            Summary = error ?? Describe(result);
            await ReloadAsync();
        }

        void ShowProgress(int step, int total)
        {
            var text = string.Format(loc.Text("Drivers.Progress"), step, total);
            var d = Application.Current?.Dispatcher;
            if (d != null && !d.CheckAccess()) d.Invoke(new Action(() => ProgressText = text));
            else ProgressText = text;
        }

        string Describe(DriverRemovalResult r)
        {
            if (r == null) return "";
            var lines = new List<string>();
            lines.Add(string.Format(loc.Text("Drivers.Result.Removed"), r.Items.Count(i => i.Value == DriverRemoval.Removed)));
            foreach (var i in r.Items.Where(i => i.Value != DriverRemoval.Removed))
                lines.Add(i.Key.Name + ": " + loc.Text("Drivers.Result." + i.Value));
            // The cleaner only tries a restore point when some entry is valid.
            if (!r.RestorePointCreated && r.Items.Any(i => i.Value != DriverRemoval.Invalid)) lines.Add(loc.Text("Drivers.NoRestorePoint"));
            return string.Join("\r\n", lines);
        }

        async Task RestoreAsync(DriverBackupRowViewModel row)
        {
            if (runner.IsBusy || row == null) return;
            var ok = false;
            try { await runner.RunAsync(() => ok = cleaner.Restore(row.Backup)); }
            catch (Exception) { ok = false; }
            Summary = loc.Text(ok ? "Drivers.RestoreOk" : "Drivers.RestoreFailed");
            await ReloadAsync();
        }

        async Task DeleteBackupAsync(DriverBackupRowViewModel row)
        {
            if (runner.IsBusy || row == null) return;
            if (confirm == null || !confirm(loc.Text("Drivers.ConfirmDeleteBackup"))) return;
            try { await runner.RunAsync(() => cleaner.DeleteBackup(row.Backup)); }
            catch (Exception e) { Summary = e.Message; }
            await ReloadAsync();
        }
    }
}
