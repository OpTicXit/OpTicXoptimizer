using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Input;
using OpTicX.App.Infrastructure;
using OpTicX.App.Profiles;
using OpTicX.Engine.Engine;
using OpTicX.Engine.Install;

namespace OpTicX.App.ViewModels
{
    // Keys are string-resource keys the view resolves per language.
    public class ProfileCard : ObservableObject
    {
        bool isActive;
        public string Id { get; set; }
        public string NameKey { get; set; }
        public string DescKey { get; set; }
        public string BenefitsKey { get; set; }
        public string Icon { get; set; }
        public int Balance { get; set; } // 1 = keeps every protection, 5 = all for speed; drawn as a bar, same order as the profiles
        public int Count { get; set; }
        public bool IsActive { get => isActive; set => Set(ref isActive, value); }
        bool isSelected;
        public bool IsSelected { get => isSelected; set => Set(ref isSelected, value); }
    }

    public class ProfilesViewModel : ObservableObject
    {
        static readonly string[] Warned = { "extremo", "torneo", "hardcore" };
        readonly IReadOnlyList<TweakRowViewModel> rows;
        readonly CliContext ctx;
        readonly OperationRunner runner;
        readonly Localizer loc;
        readonly RelayCommand confirm;
        string warningProfile, confirmText = "";
        ReviewViewModel review;
        string selectedPreview;
        ProfilePreview preview;
        static readonly Dictionary<string, string> Icons = new Dictionary<string, string>
        {
            ["seguro"] = "", ["competitivo"] = "", ["extremo"] = "", ["torneo"] = "", ["hardcore"] = "",
        };

        public ProfilesViewModel(IEnumerable<TweakRowViewModel> rows, CliContext ctx, OperationRunner runner, Localizer loc, Func<string> windowsName = null)
        {
            // Side panel (JINSHI-style): the PC at a glance, read once off the UI thread.
            Hardware = HomeViewModel.HardwareLines(null, null);
            var ui = System.Threading.SynchronizationContext.Current;
            System.Threading.Tasks.Task.Run(() =>
            {
                string win = null; try { win = windowsName?.Invoke(); } catch { }
                OpTicX.Engine.Overclock.HardwareInfo hw = null; try { hw = ctx?.Hardware?.Read(); } catch { }
                return HomeViewModel.HardwareLines(hw, win);
            }).ContinueWith(t => { void set() { Hardware = t.Result; Raise(nameof(Hardware)); } if (ui != null) ui.Post(_ => set(), null); else set(); });
            this.rows = rows.ToList(); this.ctx = ctx; this.runner = runner; this.loc = loc;
            Cards = ProfileNames.Ids.Select((i, n) => new ProfileCard
            {
                Id = i, Balance = n + 1, NameKey = "Profile." + i, DescKey = "Prof.Desc." + i, BenefitsKey = "Prof.Benefits." + i,
                Icon = Icons.TryGetValue(i, out var g) ? g : "", Count = ProfileMath.Members(this.rows, i).Count(),
            }).ToList();
            Choose = new RelayCommand(p => ChooseProfile((string)p));
            Customize = new RelayCommand(p => ChooseProfile((string)p));
            SelectPreview = new RelayCommand(p => SelectedPreview = (string)p);
            confirm = new RelayCommand(_ => OpenReview(warningProfile), _ => ShowWarning && (!NeedsTypedConfirmation || TypedOk()));
            CancelWarning = new RelayCommand(_ => { WarningProfile = null; ConfirmText = ""; });
            CloseConfirmation = new RelayCommand(_ => { confirmed = null; RaiseConfirmation(); });
            if (loc != null) loc.LanguageChanged += (s, e) => RaiseConfirmation();
            var active = ReadActive();
            foreach (var c in Cards) c.IsActive = c.Id == active;
            SelectedPreview = Cards.Any(c => c.Id == active) ? active : Cards[0].Id;
        }

        string ReadActive()
        {
            try { return ctx.ProfileFile != null && File.Exists(ctx.ProfileFile) ? File.ReadAllText(ctx.ProfileFile).Trim() : null; }
            catch { return null; }
        }

        /// <summary>When the page is shown again: options may have changed elsewhere.</summary>
        public void Refresh()
        {
            var active = ReadActive();
            foreach (var c in Cards) c.IsActive = c.Id == active;
            RefreshPreview();
        }

        void RefreshPreview()
        {
            foreach (var c in Cards) c.IsSelected = c.Id == selectedPreview;
            Preview = selectedPreview == null ? null : ProfileMath.Plan(rows, ctx, selectedPreview);
        }

        public Localizer Localizer => loc;

        // ---- what the check after the restart found
        ProfileConfirmation confirmed;
        public void ShowConfirmation(ProfileConfirmation c) { confirmed = c; RaiseConfirmation(); Refresh(); }
        void RaiseConfirmation() { foreach (var n in new[] { nameof(HasConfirmation), nameof(ConfirmationOk), nameof(ConfirmationTitle), nameof(ConfirmationText), nameof(ConfirmationFailed) }) Raise(n); }
        public bool HasConfirmation => confirmed != null;
        public bool ConfirmationOk => confirmed != null && confirmed.Failed.Count == 0;
        public string ConfirmationTitle => confirmed == null ? "" : string.Format(loc.Text(ConfirmationOk ? "Confirm.Ok" : "Confirm.Some"), ProfileNames.Label(confirmed.Profile, loc));
        public string ConfirmationText => confirmed == null ? "" : string.Format(loc.Text("Confirm.Count"), confirmed.Total - confirmed.Failed.Count, confirmed.Total)
            + (confirmed.Fixed.Count == 0 ? "" : " " + string.Format(loc.Text("Confirm.Fixed"), confirmed.Fixed.Count));
        public IReadOnlyList<string> ConfirmationFailed => confirmed == null ? new string[0]
            : confirmed.Failed.Select(id => rows.FirstOrDefault(r => r.Tweak.Id == id)).Where(r => r != null).Select(r => string.IsNullOrEmpty(r.ReasonLine ) ? r.Name : r.Name + ": " + r.ReasonLine).ToArray();
        public ICommand CloseConfirmation { get; }
        public IReadOnlyList<ProfileCard> Cards { get; }
        public IReadOnlyList<InfoLine> Hardware { get; private set; }
        public ICommand SelectPreview { get; }
        // Every checkbox is already shown in the review, so Customize opens the same review as Activate (warnings included).
        public ICommand Activate => Choose;
        public ICommand Customize { get; }
        public string SelectedPreview
        {
            get => selectedPreview;
            set { if (Set(ref selectedPreview, value)) { RefreshPreview(); Raise(nameof(SelectedPreviewNameKey)); } }
        }
        public ProfilePreview Preview { get => preview; private set { if (Set(ref preview, value)) Raise(nameof(HasPreview)); } }
        public string SelectedPreviewNameKey => "Profile." + selectedPreview;
        public bool HasPreview => preview != null;
        public string WarningKey => "Warn." + warningProfile;
        public string WarningNameKey => "Profile." + warningProfile;
        public ICommand Choose { get; }
        public ICommand ConfirmWarning => confirm;
        public ICommand CancelWarning { get; }
        public string WarningProfile
        {
            get => warningProfile;
            private set { if (Set(ref warningProfile, value)) { Raise(nameof(ShowWarning)); Raise(nameof(ShowCards)); Raise(nameof(WarningKey)); Raise(nameof(WarningNameKey)); Raise(nameof(NeedsTypedConfirmation)); confirm.RaiseCanExecuteChanged(); } }
        }
        public bool ShowWarning => warningProfile != null;
        public bool NeedsTypedConfirmation => warningProfile == "hardcore";
        public string ConfirmText { get => confirmText; set { if (Set(ref confirmText, value ?? "")) confirm.RaiseCanExecuteChanged(); } }
        public ReviewViewModel Review { get => review; private set { if (Set(ref review, value)) Raise(nameof(ShowCards)); } }
        public bool ShowCards => review == null && warningProfile == null;

        bool TypedOk() => string.Equals(confirmText.Trim(), "Hardcore", StringComparison.OrdinalIgnoreCase);

        // Same path as picking the card: warnings included.
        public void OpenReviewFor(string id) => ChooseProfile(id);

        void ChooseProfile(string id)
        {
            Review = null;
            ConfirmText = "";
            if (Warned.Contains(id)) WarningProfile = id;
            else { WarningProfile = null; OpenReview(id); }
        }

        void OpenReview(string id)
        {
            WarningProfile = null;
            ConfirmText = "";
            var r = new ReviewViewModel(id, rows, ctx, runner, loc);
            r.Closed += (s, e) =>
            {
                if (Review == r) Review = null;
                Refresh(); // statuses changed if it was applied
            };
            Review = r;
        }
    }
}
