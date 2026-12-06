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
            var all = rows.ToList();
            var members = new HashSet<TweakRowViewModel>(ProfileMath.Members(all, profile));
            bool Warn(TweakRowViewModel r) => ctx.System != null && Compatibility.NeedsLaptopWarning(r.Tweak, ctx.System);
            // Only what OpTicX saved an original for is reverted; an unreadable tweak is left out.
            bool Saved(TweakRowViewModel r) { try { return ctx.Engine.HasOriginals(r.Tweak); } catch { return false; } }
            bool AppliedNonMember(TweakRowViewModel r) => r.Tweak.Type == "toggle" && !members.Contains(r) && (r.Status == RowStatus.Applied || r.Status == RowStatus.Partial);
            NotRevertable = all.Where(r => AppliedNonMember(r) && !Saved(r)).Select(r => r.Name).ToList();
            items = members.Where(r => r.Status != RowStatus.Applied).Select(r => new ReviewItemViewModel(r, false, Warn(r), loc))
                .Concat(all.Where(r => AppliedNonMember(r) && Saved(r))
                    .Select(r => new ReviewItemViewModel(r, true, Warn(r), loc))).ToList();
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

        async Task ApplyAsync()
        {
            var chosen = items.Where(i => i.IsChecked).ToList();
            var res = new ReviewResult();
            await runner.RunAsync(() =>
            {
                Action<string> log = ctx.Log ?? (s => { });
                if (chosen.Count > 0)
                {
                    try { res.RestorePointCreated = ctx.CreateRestorePoint != null && ctx.CreateRestorePoint("OpTicXoptimizer", log); }
                    catch (Exception e) { log("error | restore point | " + e.Message); }
                }
                foreach (var i in chosen)
                {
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
                try
                {
                    (ctx.EnsureDataDir ?? (d => Directory.CreateDirectory(d)))(Path.GetDirectoryName(ctx.ProfileFile));
                    File.WriteAllText(ctx.ProfileFile, Profile);
                }
                catch (Exception e) { res.Errors.Add("profile: " + e.Message); }
                try
                {
                    var lang = loc?.Language ?? "es";
                    var text = InstallNotes.Render(ctx.Catalog, ctx.Engine, ctx.System, Profile, lang, null, DateTime.Now, ctx.NotesText);
                    var notesPath = InstallNotes.Write(ctx.DesktopDir, lang, text, ctx.NotesText);
                    res.NotesWritten = true;
                    openFile(notesPath);
                }
                catch (Exception e) { log("error | notes | " + e.Message); res.Errors.Add("notes: " + e.Message); }
            });
            // Back on the caller's (UI) thread: row status changes refresh bound views.
            foreach (var r in items.Select(i => i.Row)) r.Refresh();
            ctx.Activity?.Append(ActivityKind.ProfileChange, Profile, res.Errors.Count == 0, res.Applied + " aplicadas, " + res.Reverted + " revertidas");
            Result = res;
        }
    }
}
