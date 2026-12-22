using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Engine;

namespace OpTicX.App.ViewModels
{
    public enum RowStatus { Applied, NotApplied, Partial, RevertedByWindows, NotCompatible, Error }

    public class TweakReading { public RowStatus Status; public string Error; }

    public class TweakRowViewModel : ObservableObject
    {
        readonly CliContext ctx;
        readonly Localizer loc;
        readonly OperationRunner runner;
        RowStatus status;
        string errorMessage;
        bool isExpanded;
        readonly Func<string, bool> confirm;

        public TweakRowViewModel(TweakDefinition tweak, CliContext ctx, Localizer loc, OperationRunner runner, Func<string, bool> confirm = null, TweakReading reading = null)
        {
            this.confirm = confirm;
            Tweak = tweak; this.ctx = ctx; this.loc = loc; this.runner = runner;
            var toggle = new RelayCommand(async _ => await ToggleAsync(), _ => CanAct && !runner.IsBusy);
            var revert = new RelayCommand(async _ => await RunAsync(() => ctx.Engine.Revert(tweak), ActivityKind.Revert), _ => CanAct && !runner.IsBusy);
            var restore = new RelayCommand(async _ => await RestoreDefaultsAsync(), _ => CanAct && !runner.IsBusy);
            Toggle = toggle; Revert = revert; RestoreDefaults = restore;
            runner.PropertyChanged += (s, e) => { toggle.RaiseCanExecuteChanged(); revert.RaiseCanExecuteChanged(); restore.RaiseCanExecuteChanged(); };
            OpenSource = new RelayCommand(_ => OpenFirstSource(), _ => tweak.Sources != null && tweak.Sources.Count > 0);
            loc.LanguageChanged += (s, e) => { Raise(nameof(Name)); Raise(nameof(Does)); Raise(nameof(Tradeoff)); Raise(nameof(Benefit)); Raise(nameof(ProfilesText)); Raise(nameof(NotCompatibleText)); Raise(nameof(ReasonLine)); };
            Show(reading ?? Read(ctx, tweak));
        }

        // After an operation on this row ends.
        public event Action Changed;

        public TweakDefinition Tweak { get; }
        // Withdrawn: shown only while applied, so it can be undone.
        public bool IsRetired => Tweak.Conditions != null && Tweak.Conditions.Contains("undo-only");
        public string Name => loc.Pick(Tweak.Name);
        public string Does => loc.Pick(Tweak.Does);
        public string Tradeoff => Tweak.Tradeoff == null ? "" : loc.Pick(Tweak.Tradeoff);
        public string Benefit => Tweak.Benefit == null ? "" : loc.Pick(Tweak.Benefit);
        public bool HasBenefit => !string.IsNullOrEmpty(Benefit);
        // Explanation only: the card shows no switch.
        public bool IsInfo => Tweak.Type == "info";
        public bool HasSwitch => !IsInfo && !IsAction;
        // One rule for every "applied of total": guides, DNS servers and withdrawn options that are off are not things to apply.
        public bool Counts => !IsInfo && Category != CatalogViewModel.HiddenCategory && (!IsRetired || IsOn);
        public bool HasUndo => !IsInfo;
        public bool IsNew => Tweak.Since == CatalogViewModel.NewVersion;
        public bool Heat => Tweak.Heat;
        public bool IsExperimental => Tweak.Experimental;
        // Catalog texts say "needs a restart" when the change waits for one.
        public bool NeedsRestart => Tweak.Does?.En != null && Tweak.Does.En.IndexOf("needs a restart", StringComparison.OrdinalIgnoreCase) >= 0;
        public string ProfilesText => Tweak.Profiles == null || Tweak.Profiles.Count == 0 ? loc.Text("Cat.NoProfiles") : string.Join(", ", Tweak.Profiles.Select(p => ProfileNames.Label(p, loc.Language)));
        public string Category => Tweak.Category;
        public string CategoryGlyph => CatalogViewModel.CategoryIcon(Tweak.Category);
        // Raw id (low|medium|high); the view maps it to a localized label.
        public string Risk => Tweak.Risk;
        public bool IsAction => Tweak.Type == "action";
        // Tamper Protection can't be switched off by script, so those functions are skipped, not "incompatible".
        public string NotCompatibleText => loc.Text(Tweak.Conditions != null && Tweak.Conditions.Contains("tamper-off") ? "Catalog.SkippedTamper" : "Status.NotCompatible");
        // Visible explanation for a NotCompatible row: the tamper skip text, or the build/condition reason.
        public string ReasonLine => status != RowStatus.NotCompatible ? "" : Tweak.Conditions != null && Tweak.Conditions.Contains("tamper-off") ? NotCompatibleText : IncompatibleReason ?? "";
        public bool HasTradeoff => !string.IsNullOrEmpty(Tradeoff);

        public RowStatus Status { get => status; private set { if (Set(ref status, value)) { Raise(nameof(IsOn)); Raise(nameof(ReasonLine)); } } }
        public string ErrorMessage { get => errorMessage; private set { if (Set(ref errorMessage, value)) Raise(nameof(HasError)); } }
        public bool HasError => errorMessage != null;
        public string IncompatibleReason { get; private set; }
        public bool IsOn => status == RowStatus.Applied || status == RowStatus.Partial;
        public bool IsExpanded { get => isExpanded; set => Set(ref isExpanded, value); }

        public ICommand Toggle { get; }
        public ICommand Revert { get; }
        public ICommand RestoreDefaults { get; }
        public ICommand OpenSource { get; }

        bool CanAct => !IsInfo && status != RowStatus.NotCompatible;

        // Reads the state without touching the window, so it can run on any thread; a read failure (e.g. a corrupt backup file) marks only this row.
        public static TweakReading Read(CliContext ctx, TweakDefinition t)
        {
            try
            {
                var state = ctx.Engine.Detect(t);
                return new TweakReading
                {
                    Status = state == TweakState.NotCompatible ? RowStatus.NotCompatible
                                        // DNS providers share their saved originals, so a saved value says nothing about this one.
                    : (state == TweakState.NotApplied || state == TweakState.Partial) && t.Category != CatalogViewModel.HiddenCategory && ctx.Engine.HasOriginals(t) ? RowStatus.RevertedByWindows
                    : state == TweakState.Applied ? RowStatus.Applied
                    : state == TweakState.Partial ? RowStatus.Partial : RowStatus.NotApplied,
                };
            }
            catch (Exception e) { return new TweakReading { Status = RowStatus.Error, Error = e.Message }; }
        }

        public void Refresh() => Show(Read(ctx, Tweak));

        public void Show(TweakReading r)
        {
            if (r.Error != null) ctx.Log?.Invoke("error | " + Tweak.Id + " | " + r.Error);
            else
            {
                IncompatibleReason = r.Status == RowStatus.NotCompatible ? Reason() : null;
                Raise(nameof(IncompatibleReason)); Raise(nameof(ReasonLine));
            }
            ErrorMessage = r.Error;
            Status = r.Status;
        }

        // Actions always run; only toggles revert when on.
        public Task ToggleAsync()
        {
            var revert = IsOn && !IsAction;
            if (!revert && CanAct && Tweak.Risk == "high" && confirm != null
                && !confirm(string.Format(loc.Text("Catalog.HighRiskConfirm"), Name, Tradeoff)))
            {
                Raise(nameof(IsOn)); // flips the switch back
                return Task.CompletedTask;
            }
            return RunAsync(() => { if (revert) ctx.Engine.Revert(Tweak); else ctx.Engine.Apply(Tweak); }, revert ? ActivityKind.Revert : ActivityKind.Apply);
        }

        public Task RestoreDefaultsAsync() => RunAsync(() => ctx.Engine.RestoreDefaults(Tweak), ActivityKind.Revert);

        // Runs through the shared runner, then re-reads the state; a failure only marks this row
        // and the switch keeps following the detected state.
        async Task RunAsync(Action work, ActivityKind kind)
        {
            if (!CanAct || runner.IsBusy) { Raise(nameof(IsOn)); return; } // resets a switch the user already flipped
            string error = null;
            try { await runner.RunAsync(work); }
            catch (Exception e)
            {
                ctx.Log?.Invoke("error | " + Tweak.Id + " | " + e.Message);
                error = e.Message == OpTicX.Engine.Changes.DiscordSettingChange.Open ? loc.Text("Discord.Close") : e.Message == OpTicX.Engine.Tools.UsbRates.IntegrityNeeded ? loc.Text("UsbRate.BlocksIntegrity") : e.Message;
            }
            ctx.Activity?.Append(kind, Tweak.Id, error == null);
            Refresh();
            if (error != null) ErrorMessage = error;
            Raise(nameof(IsOn));
            Changed?.Invoke();
        }

        string Reason()
        {
            if (Tweak.Conditions != null && Tweak.Conditions.Contains("tamper-off")) return ""; // "Se omite" already says why
            var w = Tweak.Windows;
            if (w != null && (w.Min != null || w.Max != null)) return "Windows build " + w.Min + "-" + w.Max;
            return Tweak.Conditions != null ? string.Join(", ", Tweak.Conditions) : "";
        }

        void OpenFirstSource()
        {
            // Only web links from the catalog; anything else is ignored.
            if (Uri.TryCreate(Tweak.Sources[0], UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttps || u.Scheme == Uri.UriSchemeHttp))
            {
                try { Process.Start(new ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true }); }
                catch (Exception e) { ctx.Log?.Invoke("error | open source | " + Tweak.Id + " | " + e.Message); }
            }
        }
    }
}
