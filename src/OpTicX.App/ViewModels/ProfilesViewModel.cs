using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Engine;

namespace OpTicX.App.ViewModels
{
    // Keys are string-resource keys the view resolves per language.
    public class ProfileCard
    {
        public string Id { get; set; }
        public string NameKey { get; set; }
        public string DescKey { get; set; }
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

        public ProfilesViewModel(IEnumerable<TweakRowViewModel> rows, CliContext ctx, OperationRunner runner, Localizer loc)
        {
            this.rows = rows.ToList(); this.ctx = ctx; this.runner = runner; this.loc = loc;
            Choose = new RelayCommand(p => ChooseProfile((string)p));
            confirm = new RelayCommand(_ => OpenReview(warningProfile), _ => ShowWarning && (!NeedsTypedConfirmation || TypedOk()));
            CancelWarning = new RelayCommand(_ => { WarningProfile = null; ConfirmText = ""; });
        }

        public Localizer Localizer => loc;
        public IReadOnlyList<ProfileCard> Cards { get; } = ProfileNames.Ids.Select(i => new ProfileCard { Id = i, NameKey = "Profile." + i, DescKey = "Prof.Desc." + i }).ToList();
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
            r.Closed += (s, e) => { if (Review == r) Review = null; };
            Review = r;
        }
    }
}
