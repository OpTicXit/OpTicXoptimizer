using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Data;
using System.Windows.Input;
using OpTicX.App.Infrastructure;
using OpTicX.App.Profiles;
using OpTicX.Engine.Engine;
using OpTicX.Engine.Install;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.App.ViewModels
{
    public class ReviewResult
    {
        // Properties, not fields: the page binds to them, and WPF shows nothing for a field.
        public int Applied { get; set; }
        public int Reverted { get; set; }
        /// <summary>Settings of the profile that are on now, of those that should be.</summary>
        public int Active { get; set; }
        public int Total { get; set; }
        public List<string> Errors { get; } = new List<string>();
        public bool RestorePointCreated { get; set; }
        public bool NotesWritten { get; set; }
    }

    public class ReviewViewModel : ObservableObject
    {
        readonly CliContext ctx;
        readonly OperationRunner runner;
        readonly Localizer loc;
        readonly Action<string> openFile;
        readonly List<ReviewItemViewModel> items;
        readonly List<TweakRowViewModel> settled; // of the profile and already on: checked again when applying
        readonly RelayCommand apply;
        ReviewResult result;
        public const int RestartSeconds = 30;

        public ReviewViewModel(string profile, IEnumerable<TweakRowViewModel> rows, CliContext ctx, OperationRunner runner, Localizer loc = null, Action<string> openFile = null)
        {
            Profile = profile; this.ctx = ctx; this.runner = runner; this.loc = loc;
            this.openFile = openFile ?? OpenWithShell;
            var all = rows.ToList();
            var plan = ProfileMath.Plan(all, ctx, profile);
            settled = ProfileMath.Members(all, profile).Except(plan.ToApply).ToList();
            bool Warn(TweakRowViewModel r) => ctx.System != null && Compatibility.NeedsLaptopWarning(r.Tweak, ctx.System);
            NotRevertable = plan.NotRevertable.Select(r => r.Name).ToList();
            items = plan.ToApply.Select(r => new ReviewItemViewModel(r, false, Warn(r), loc, OpTicX.Engine.Changes.PowerSchemeChange.LeavesUsersPlan(r.Tweak, ctx.Commands)))
                .Concat(plan.ToRevert.Select(r => new ReviewItemViewModel(r, true, Warn(r), loc))).ToList();
            ToApplyCount = items.Count(i => !i.IsRevert);
            ToRevertCount = items.Count(i => i.IsRevert);
            foreach (var i in items)
                i.PropertyChanged += (s, e) => { if (e.PropertyName == nameof(ReviewItemViewModel.IsChecked)) { Raise(nameof(CheckedCount)); Raise(nameof(ApplyText)); apply.RaiseCanExecuteChanged(); } };
            if (loc != null) loc.LanguageChanged += (s, e) => { Raise(nameof(ApplyText)); Raise(nameof(Language)); Raise(nameof(ProfileLabel)); Raise(nameof(CountsText)); Raise(nameof(ActiveText)); Raise(nameof(RestartText)); };
            var view = new ListCollectionView(items);
            view.GroupDescriptions.Add(new PropertyGroupDescription("Row.Category"));
            Items = view;
            apply = new RelayCommand(async _ => { await ApplyAsync(); await RestartAsync(RestartSeconds); }, _ => result == null && !runner.IsBusy && (CheckedCount > 0 || Again));
            RestartNow = new RelayCommand(async _ => await RestartAsync(0));
            CancelRestart = new RelayCommand(async _ => await StopRestartAsync());
            var cancel = new RelayCommand(_ => Closed?.Invoke(this, EventArgs.Empty), _ => !runner.IsBusy);
            Cancel = cancel;
            runner.PropertyChanged += (s, e) => { apply.RaiseCanExecuteChanged(); cancel.RaiseCanExecuteChanged(); };
        }

        // Raised by Cancel, which also serves as "close" once the result is shown.
        public event EventHandler Closed;

        public string Profile { get; }
        public string Language => loc?.Language;
        public string ProfileLabel => ProfileNames.Label(Profile, loc);
        public ICollectionView Items { get; }
        // Applied outside the profile but with no saved original: shown, never reverted.
        public IReadOnlyList<string> NotRevertable { get; }
        public bool HasNotRevertable => NotRevertable.Count > 0;
        public int ToApplyCount { get; }
        public int ToRevertCount { get; }
        public int TotalCount => items.Count;
        public int CheckedCount => items.Count(i => i.IsChecked);
        public ICommand Apply => apply;
        public ICommand Cancel { get; }
        public ReviewResult Result { get => result; private set { if (Set(ref result, value)) { Raise(nameof(IsDone)); Raise(nameof(NotDone)); Raise(nameof(NoRestorePoint)); Raise(nameof(HasErrors)); Raise(nameof(ActiveText)); apply.RaiseCanExecuteChanged(); } } }
        public bool IsDone => result != null;
        public bool NotDone => result == null;
        public bool NoRestorePoint => result != null && !result.RestorePointCreated;
        public bool HasErrors => result != null && result.Errors.Count > 0;

        public string CountsText => string.Format(T("Rev.Counts", "Se aplican {0} · se revierten {1}", "{0} to apply · {1} to revert"), ToApplyCount, ToRevertCount);
        /// <summary>Everything is on already, but for the power plan the user chose to keep: applying checks each one again.</summary>
        public bool Again => settled.Count > 0 && items.All(i => i.KeepsPlan && !i.IsChecked);
        public string ActiveText => result == null ? "" : string.Format(T("Rev.Active", "Ajustes del perfil activos ahora: {0} de {1}", "Profile settings on now: {0} of {1}"), result.Active, result.Total);

        // ---- the restart that confirms the profile
        bool restarting;
        public bool Restarting { get => restarting; private set { if (Set(ref restarting, value)) { Raise(nameof(NotRestarting)); Raise(nameof(RestartText)); } } }
        public bool NotRestarting => !restarting;
        public ICommand RestartNow { get; }
        public ICommand CancelRestart { get; }
        public string RestartText => restarting
            ? string.Format(T("Rev.Restarting", "El PC se reinicia en {0} segundos para confirmar los cambios. Guarda tu trabajo.", "The PC restarts in {0} seconds to confirm the changes. Save your work."), RestartSeconds)
            : T("Rev.Reboot", "Reinicia el PC para que todos los cambios surtan efecto.", "Restart the PC so every change takes effect.");

        async Task RestartAsync(int seconds)
        {
            // Nothing went in: a restart would confirm nothing.
            if (ctx.Commands == null || result == null || (result.Active == 0 && result.Reverted == 0)) return;
            var res = new ReapplyResult(); var text = RestartMessage;
            await runner.RunWhenIdleAsync(() =>
            {
                if (seconds == 0) try { ctx.Commands.Run("shutdown.exe", "/a"); } catch (Exception) { } // the one already counting down
                ProfileReapply.Restart(ctx, text, res, seconds);
            });
            foreach (var e in res.Errors) ctx.Log?.Invoke("error | restart | " + e);
            Restarting = res.RestartRequested;
        }

        string RestartMessage => string.Format(T("Rev.RestartMessage", "OpTicX ha aplicado el perfil {0}. El PC se reinicia para confirmar los cambios.", "OpTicX applied the {0} profile. The PC restarts to confirm the changes."), ProfileLabel);

        async Task StopRestartAsync()
        {
            await runner.RunWhenIdleAsync(() => { try { ctx.Commands.Run("shutdown.exe", "/a"); } catch (Exception e) { ctx.Log?.Invoke("error | restart | " + e.Message); } });
            Restarting = false;
        }

        string T(string key, string es, string en) => loc?.Text(key, es, en) ?? en;
        public string ApplyText => Again ? T("Rev.Again", "Volver a aplicar", "Apply again") : string.Format(T("Rev.ApplyCount", "Aplicar {0} de {1}", "Apply {0} of {1}"), CheckedCount, TotalCount);

        void OpenWithShell(string path)
        {
            try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
            catch (Exception e) { (ctx.Log ?? (s => { }))("error | notes-open | " + e.Message); } // the notes are already on the desktop; opening them is a courtesy
        }

        /// <summary>For a laptop used on battery: settings that raise power use or heat stay out.</summary>
        public void LeaveOutPowerHungry()
        {
            foreach (var i in items.Where(i => !i.IsRevert && Compatibility.PowerHungry(i.Row.Tweak))) i.IsChecked = false;
        }

        /// <summary>Settings that do nothing or do harm on that kind of disk stay out.</summary>
        public void LeaveOutForDisk(string disk)
        {
            foreach (var i in items.Where(i => !i.IsRevert && Compatibility.WrongForDisk(i.Row.Tweak, disk))) i.IsChecked = false;
        }

        // progress: position, how many, name of the setting. Position 0 = saving how things are now; past the last = checking the result.
        public async Task ApplyAsync(Action<int, int, string> progress = null)
        {
            var chosen = items.Where(i => i.IsChecked).ToList();
            var res = new ReviewResult();
            System.Collections.Generic.List<TweakReading> read = null;
            var wanted = chosen.Where(i => !i.IsRevert).Select(i => i.Row).Concat(settled).ToList();
            var rowsRead = items.Select(i => i.Row).Concat(settled).ToList();
            var failed = new HashSet<TweakRowViewModel>();
            // Never dropped because something else was running: it waits its turn.
            try { await runner.RunWhenIdleAsync(() =>
            {
                Action<string> log = ctx.Log ?? (s => { });
                using ((ctx.Commands as OpTicX.Engine.SystemAccess.BatchRunner)?.Batch())
                {
                progress?.Invoke(0, chosen.Count, null);
                if (chosen.Count > 0 || Again)
                {
                    try { res.RestorePointCreated = ctx.CreateRestorePoint != null && ctx.CreateRestorePoint("OpTicXoptimizer", log); }
                    catch (Exception e) { log("error | restore point | " + e.Message); }
                    // A photo of before, so the Log page can show what this apply changed.
                    var dir = OpTicX.Engine.Tools.Snapshots.DirFor(ctx.LogFile);
                    if (dir != null && ctx.Engine != null)
                        try { OpTicX.Engine.Tools.Snapshots.Save(dir, DateTime.Now, OpTicX.Engine.Tools.Snapshots.Take(ctx.Services, ctx.Startup, ctx.Catalog?.Tweaks, t => ctx.Engine.Detect(t))); }
                        catch (Exception e) { log("error | snapshot | " + e.Message); }
                }
                var at = 0;
                void Fail(TweakRowViewModel r, Exception e)
                {
                    log("error | " + r.Tweak.Id + " | " + e.Message);
                    failed.Add(r); res.Errors.Add(r.Name + ": " + e.Message);
                }
                // Undone first: what goes out may share a value with what comes in.
                foreach (var i in chosen.OrderBy(i => i.IsRevert ? 0 : 1))
                {
                    progress?.Invoke(++at, chosen.Count, i.Row.Name);
                    try
                    {
                        if (i.IsRevert) { ctx.Engine.RevertSaved(i.Row.Tweak); res.Reverted++; }
                        else ctx.Engine.Apply(i.Row.Tweak);
                    }
                    catch (Exception e) { Fail(i.Row, e); }
                }
                // Read back, the ones that were on when the review opened too: a value that did not stay is written once more.
                foreach (var r in wanted.Where(r => !failed.Contains(r)))
                    try { if (ctx.Engine.Detect(r.Tweak) != TweakState.Applied) { log("again | " + r.Tweak.Id); ctx.Engine.Apply(r.Tweak); } }
                    catch (Exception e) { Fail(r, e); }
                progress?.Invoke(chosen.Count + 1, chosen.Count, null);
                try
                {
                    (ctx.EnsureDataDir ?? (d => Directory.CreateDirectory(d)))(Path.GetDirectoryName(ctx.ProfileFile));
                    SafeFile.WriteText(ctx.ProfileFile, Profile);
                }
                catch (Exception e) { res.Errors.Add("profile: " + e.Message); }
                // Every profile apply keeps the boot menu, WinRE and the Recovery page usable (as the playbook does).
                try { BootGuard.Run(ctx.Commands, ctx.Registry, log); } catch (Exception e) { log("error | boot-guard | " + e.Message); }
                try { if (ctx.ReapplyFile != null) ProfileReapply.MarkDone(ctx.ReapplyFile, typeof(ReviewViewModel).Assembly.GetName().Version, ctx.EnsureDataDir); }
                catch (Exception e) { log("error | reapply marker | " + e.Message); }
                try
                {
                    var lang = loc?.Language ?? "es";
                    var text = InstallNotes.Render(ctx.Catalog, ctx.Engine, ctx.System, Profile, lang, null, DateTime.Now, ctx.NotesText);
                    var notesPath = InstallNotes.Write(ctx.DesktopDir, lang, text, ctx.NotesText);
                    res.NotesWritten = true;
                    openFile(notesPath);
                }
                catch (Exception e) { log("error | notes | " + e.Message); res.Errors.Add("notes: " + e.Message); }
                read = rowsRead.Select(r => TweakRowViewModel.Read(ctx, r.Tweak)).ToList(); // takes seconds: not on the window's thread
                ProfileReapply.CheckLater(ctx, Profile, rowsRead.Where((r, n) => read[n].Status == RowStatus.Applied && wanted.Contains(r)).Select(r => r.Tweak.Id));
                }
            }); }
            catch (Exception e) { (ctx.Log ?? (s => { }))("error | profile | " + e); res.Errors.Add(e.Message); }
            // Back on the caller's (UI) thread: row status changes refresh bound views.
            for (var i = 0; i < rowsRead.Count; i++) if (read != null) rowsRead[i].Show(read[i]); else rowsRead[i].Refresh();
            // Counted from what Windows says now, and nothing that is missing goes unsaid.
            res.Total = wanted.Count;
            res.Active = wanted.Count(r => r.Status == RowStatus.Applied);
            res.Applied = chosen.Count(i => !i.IsRevert && i.Row.Status == RowStatus.Applied);
            foreach (var r in wanted.Where(r => r.Status != RowStatus.Applied && !failed.Contains(r)))
                res.Errors.Add(r.Name + ": " + (r.Status == RowStatus.NotCompatible && !string.IsNullOrEmpty(r.ReasonLine) ? r.ReasonLine
                    : r.ErrorMessage ?? T("Rev.NotKept", "Windows no ha guardado este ajuste. Se intentará otra vez al reiniciar.", "Windows did not keep this setting. It is tried again after the restart.")));
            ctx.Activity?.Append(ActivityKind.ProfileChange, Profile, res.Errors.Count == 0, res.Applied + " aplicadas, " + res.Reverted + " revertidas");
            Result = res;
        }
    }
}
