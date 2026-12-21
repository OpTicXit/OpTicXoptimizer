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

namespace OpTicX.App.ViewModels
{
    public class ReviewResult
    {
        public int Applied;
        public int Reverted;
        public List<string> Errors = new List<string>();
        public bool RestorePointCreated;
        public bool NotesWritten;
    }

    public class ReviewViewModel : ObservableObject
    {
        readonly CliContext ctx;
        readonly OperationRunner runner;
        readonly Localizer loc;
        readonly Action<string> openFile;
        readonly List<ReviewItemViewModel> items;
        readonly RelayCommand apply;
        ReviewResult result;

        public ReviewViewModel(string profile, IEnumerable<TweakRowViewModel> rows, CliContext ctx, OperationRunner runner, Localizer loc = null, Action<string> openFile = null)
        {
            Profile = profile; this.ctx = ctx; this.runner = runner; this.loc = loc;
            this.openFile = openFile ?? OpenWithShell;
            var plan = ProfileMath.Plan(rows, ctx, profile);
            bool Warn(TweakRowViewModel r) => ctx.System != null && Compatibility.NeedsLaptopWarning(r.Tweak, ctx.System);
            NotRevertable = plan.NotRevertable.Select(r => r.Name).ToList();
            items = plan.ToApply.Select(r => new ReviewItemViewModel(r, false, Warn(r), loc))
                .Concat(plan.ToRevert.Select(r => new ReviewItemViewModel(r, true, Warn(r), loc))).ToList();
            ToApplyCount = items.Count(i => !i.IsRevert);
            ToRevertCount = items.Count(i => i.IsRevert);
            foreach (var i in items)
                i.PropertyChanged += (s, e) => { if (e.PropertyName == nameof(ReviewItemViewModel.IsChecked)) { Raise(nameof(CheckedCount)); Raise(nameof(ApplyText)); apply.RaiseCanExecuteChanged(); } };
            if (loc != null) loc.LanguageChanged += (s, e) => { Raise(nameof(ApplyText)); Raise(nameof(ProfileLabel)); Raise(nameof(CountsText)); };
            var view = new ListCollectionView(items);
            view.GroupDescriptions.Add(new PropertyGroupDescription("Row.Category"));
            Items = view;
            apply = new RelayCommand(async _ => await ApplyAsync(), _ => result == null && !runner.IsBusy && CheckedCount > 0);
            var cancel = new RelayCommand(_ => Closed?.Invoke(this, EventArgs.Empty), _ => !runner.IsBusy);
            Cancel = cancel;
            runner.PropertyChanged += (s, e) => { apply.RaiseCanExecuteChanged(); cancel.RaiseCanExecuteChanged(); };
        }

        // Raised by Cancel, which also serves as "close" once the result is shown.
        public event EventHandler Closed;

        public string Profile { get; }
        public string ProfileLabel => ProfileNames.Label(Profile, loc?.Language ?? "en");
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
        public ReviewResult Result { get => result; private set { if (Set(ref result, value)) { Raise(nameof(IsDone)); Raise(nameof(NotDone)); Raise(nameof(NoRestorePoint)); Raise(nameof(HasErrors)); apply.RaiseCanExecuteChanged(); } } }
        public bool IsDone => result != null;
        public bool NotDone => result == null;
        public bool NoRestorePoint => result != null && !result.RestorePointCreated;
        public bool HasErrors => result != null && result.Errors.Count > 0;

        public string CountsText => string.Format(Es ? "Se aplican {0} · se revierten {1}" : "{0} to apply · {1} to revert", ToApplyCount, ToRevertCount);
        bool Es => loc != null && loc.Language == "es";
        public string ApplyText => string.Format(Es ? "Aplicar {0} de {1}" : "Apply {0} of {1}", CheckedCount, TotalCount);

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
            await runner.RunAsync(() =>
            {
                Action<string> log = ctx.Log ?? (s => { });
                using ((ctx.Commands as OpTicX.Engine.SystemAccess.BatchRunner)?.Batch())
                {
                progress?.Invoke(0, chosen.Count, null);
                if (chosen.Count > 0)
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
                foreach (var i in chosen)
                {
                    progress?.Invoke(++at, chosen.Count, i.Row.Name);
                    try
                    {
                        if (i.IsRevert) { ctx.Engine.RevertSaved(i.Row.Tweak); res.Reverted++; }
                        else if (ctx.Engine.Apply(i.Row.Tweak)) res.Applied++;
                    }
                    catch (Exception e)
                    {
                        log("error | " + i.Row.Tweak.Id + " | " + e.Message);
                        res.Errors.Add(i.Row.Tweak.Id + ": " + e.Message);
                    }
                }
                progress?.Invoke(chosen.Count + 1, chosen.Count, null);
                try
                {
                    (ctx.EnsureDataDir ?? (d => Directory.CreateDirectory(d)))(Path.GetDirectoryName(ctx.ProfileFile));
                    File.WriteAllText(ctx.ProfileFile, Profile);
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
                read = items.Select(i => TweakRowViewModel.Read(ctx, i.Row.Tweak)).ToList(); // takes seconds: not on the window's thread
                }
            });
            // Back on the caller's (UI) thread: row status changes refresh bound views.
            for (var i = 0; i < items.Count; i++) if (read != null) items[i].Row.Show(read[i]); else items[i].Row.Refresh();
            ctx.Activity?.Append(ActivityKind.ProfileChange, Profile, res.Errors.Count == 0, res.Applied + " aplicadas, " + res.Reverted + " revertidas");
            Result = res;
        }
    }
}
