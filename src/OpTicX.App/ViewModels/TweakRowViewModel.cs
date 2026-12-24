using System;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Engine;

namespace OpTicX.App.ViewModels
{
    public enum RowStatus { Applied, NotApplied, Partial, RevertedByWindows, NotCompatible, Error }

    public class TweakReading { public RowStatus Status; public string Error; public bool FromWindows, Gone, ByProfile; }

    public class TweakRowViewModel : ObservableObject
    {
        readonly CliContext ctx;
        readonly Localizer loc;
        readonly OperationRunner runner;
        RowStatus status;
        string errorMessage;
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
            OpenUpdate = new RelayCommand(_ => Open("ms-settings:windowsupdate"));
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
        // Windows already brings it on: the card says so instead of showing a switch that would do nothing.
        bool fromWindows;
        public bool FromWindows { get => fromWindows; private set { if (Set(ref fromWindows, value)) foreach (var n in new[] { nameof(HasSwitch), nameof(HasUndo), nameof(ReasonLine), nameof(NeedsRestart) }) Raise(n); } }
        // What it takes away is not on this PC: done. The switch stays on and there is nothing to undo.
        bool gone, byProfile;
        public bool Gone { get => gone; private set { if (Set(ref gone, value)) { Raise(nameof(HasUndo)); Raise(nameof(ReasonLine)); } } }
        string UndoneText => status == RowStatus.RevertedByWindows && OpTicX.Engine.Install.Keeper.Asks(Tweak) ? loc.Text(Category == "security" ? "Cat.AskSecurity" : "Cat.AskApp") : "";
        public bool HasSwitch => !IsInfo && !IsAction && !fromWindows;
        // One rule for every "applied of total": guides, DNS servers and withdrawn options that are off are not things to apply.
        public bool Counts => !IsInfo && Category != CatalogViewModel.HiddenCategory && (!IsRetired || IsOn);
        /// <summary>Nothing to apply, so no risk to warn about.</summary>
        public bool ShowsRisk => !IsInfo;
        public bool HasUndo => !IsInfo && !fromWindows && !gone;
        public bool IsNew => Tweak.Since == CatalogViewModel.NewVersion;
        public bool Heat => Tweak.Heat;
        public bool IsExperimental => Tweak.Experimental;
        // Catalog texts say "needs a restart" when the change waits for one.
        public bool NeedsRestart => !fromWindows && Tweak.Does?.En != null && Tweak.Does.En.IndexOf("needs a restart", StringComparison.OrdinalIgnoreCase) >= 0;
        public string ProfilesText => Tweak.Profiles == null || Tweak.Profiles.Count == 0 ? loc.Text("Cat.NoProfiles") : string.Join(", ", Tweak.Profiles.Select(p => ProfileNames.Label(p, loc)));
        public string Category => Tweak.Category;
        public string CategoryGlyph => CatalogViewModel.CategoryIcon(Tweak.Category);
        // Raw id (low|medium|high); the view maps it to a localized label.
        public string Risk => Tweak.Risk;
        public bool IsAction => Tweak.Type == "action";
        // Tamper Protection can't be switched off by script, so those functions are skipped, not "incompatible".
        public string NotCompatibleText => loc.Text(Tweak.Conditions != null && Tweak.Conditions.Contains("tamper-off") ? "Catalog.SkippedTamper" : "Status.NotCompatible");
        // Visible explanation for a NotCompatible row: the tamper skip text, or the build/condition reason.
        public string ReasonLine => gone ? loc.Text("Cat.Gone") : byProfile ? loc.Text("Cat.ByProfile") : UndoneText.Length > 0 ? UndoneText : fromWindows ? loc.Text("Featured.FromWindows") : IsIncluded ? loc.Text("Featured.Included") : IsInfo && MissingUpdate is string m ? UpdateText(m) : status != RowStatus.NotCompatible ? CpuText : Tweak.Conditions != null && Tweak.Conditions.Contains("tamper-off") ? NotCompatibleText : IncompatibleReason ?? "";
        public bool HasTradeoff => !string.IsNullOrEmpty(Tradeoff);

        public RowStatus Status { get => status; private set { if (Set(ref status, value)) { Raise(nameof(IsOn)); Raise(nameof(ReasonLine)); } } }
        public string ErrorMessage { get => errorMessage; private set { if (Set(ref errorMessage, value)) Raise(nameof(HasError)); } }
        public bool HasError => errorMessage != null;
        // Why, in the language shown now.
        bool notHere;
        // The feature comes in a Windows update this PC does not have yet.
        CpuFit Cpu => CpuFits.Of(Tweak.Cpu, ctx.System);
        string CpuText => Cpu == CpuFit.Unknown ? "" : string.Format(loc.Text("Info.Cpu." + Cpu), CpuFits.Short(ctx.System.CpuName));
        string MissingUpdate => ctx.System == null || Cpu == CpuFit.No || Compatibility.Failing(Tweak, ctx.System) != null ? null
            : Tweak.Update is UpdateSpec u ? (ctx.System.HasUpdate(u.Build, u.Revision) == false ? u.Month : null)
            : !notHere ? null : Tweak.Changes?.Select(c => c.Feature).FirstOrDefault(f => f != null && ctx.System.HasUpdate(26100, f.Revision) == false)?.Update;
        public bool NeedsUpdate => MissingUpdate != null;
        // An improvement with no switch that this Windows already has.
        public bool IsIncluded => Cpu != CpuFit.No && Tweak.Update is UpdateSpec u && ctx.System?.HasUpdate(u.Build, u.Revision) == true;
        string UpdateText(string month) => string.Format(loc.Text("Why.update"),
            DateTime.ParseExact(month, "yyyy-MM", CultureInfo.InvariantCulture).ToString("Y", CultureInfo.GetCultureInfo(loc.Language == "pt" ? "pt-BR" : loc.Language)), ctx.System.Build + "." + ctx.System.Revision);
        public string IncompatibleReason => notHere ? Reason() : null;
        public bool IsOn => status == RowStatus.Applied || status == RowStatus.Partial;

        public ICommand Toggle { get; }
        public ICommand Revert { get; }
        public ICommand RestoreDefaults { get; }
        public ICommand OpenSource { get; }
        public ICommand OpenUpdate { get; }
        /// <summary>The page that sets this up, when there is one and it is for this PC.</summary>
        public Page? SetupPage => (Tweak.Id == IntelApoViewModel.CardId || Tweak.Id == IntelApoViewModel.BinaryId) && (Cpu == CpuFit.Yes || Cpu == CpuFit.Limited) ? Page.IntelApo
            : Tweak.Id == RadeonProfilesViewModel.CardId && ctx.System?.GpuVendors?.Contains("amd") == true ? Page.RadeonProfiles : (Page?)null;
        public bool HasSetup => SetupPage != null;

        bool CanAct => !IsInfo && !fromWindows && !gone && status != RowStatus.NotCompatible;

        // Reads the state without touching the window, so it can run on any thread; a read failure (e.g. a corrupt backup file) marks only this row.
        public static TweakReading Read(CliContext ctx, TweakDefinition t)
        {
            try
            {
                var look = ctx.Engine.Look(t); var state = look.State;
                return new TweakReading
                {
                    Gone = look.Gone, ByProfile = look.ByProfile && !look.Undone,
                    FromWindows = !look.Gone && state == TweakState.Applied && ctx.Engine.FromWindows(t),
                    Status = state == TweakState.NotCompatible ? RowStatus.NotCompatible
                                        // DNS providers share their saved originals, so a saved value says nothing about this one.
                    : look.Undone && t.Category != CatalogViewModel.HiddenCategory ? RowStatus.RevertedByWindows
                    : state == TweakState.Applied ? RowStatus.Applied
                    : state == TweakState.Partial ? RowStatus.Partial : RowStatus.NotApplied,
                };
            }
            catch (Exception e) { return new TweakReading { Status = RowStatus.Error, Error = e.Message }; }
        }

        public void Refresh() => Show(Read(ctx, Tweak));

        // The order things were asked in: a slow reading never covers the result of something newer.
        static int clock;
        int shown;
        public static int Now() => System.Threading.Interlocked.Increment(ref clock);

        /// <summary>A reading asked for at that moment (see Now): ignored when the row already shows something newer.</summary>
        public void Show(TweakReading r, int asked)
        {
            if (asked < shown) return;
            Show(r); shown = asked;
        }

        public void Show(TweakReading r)
        {
            shown = Now();
            if (r.Error != null) ctx.Log?.Invoke("error | " + Tweak.Id + " | " + r.Error);
            else
            {
                notHere = r.Status == RowStatus.NotCompatible;
                Raise(nameof(IncompatibleReason)); Raise(nameof(ReasonLine)); Raise(nameof(NeedsUpdate));
            }
            ErrorMessage = r.Error;
            FromWindows = r.FromWindows; Gone = r.Gone; byProfile = r.ByProfile;
            Status = r.Status;
            Raise(nameof(ReasonLine));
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
            string error = null; TweakReading after = null; shown = Now();
            // The new state is read in the same operation: some options ask Windows with a program, and the window would wait for it.
            try { await runner.RunAsync(() => { try { work(); } finally { after = Read(ctx, Tweak); } }); }
            catch (Exception e)
            {
                ctx.Log?.Invoke("error | " + Tweak.Id + " | " + e.Message);
                error = e.Message == OpTicX.Engine.Changes.DiscordSettingChange.Open ? loc.Text("Discord.Close") : e.Message == OpTicX.Engine.Tools.UsbRates.IntegrityNeeded ? loc.Text("UsbRate.BlocksIntegrity") : e.Message;
            }
            ctx.Activity?.Append(kind, Tweak.Id, error == null);
            if (after != null) Show(after); else Refresh();
            if (error != null) ErrorMessage = error;
            Raise(nameof(IsOn));
            Changed?.Invoke();
        }

        string Reason()
        {
            if (Tweak.Conditions != null && Tweak.Conditions.Contains("tamper-off")) return ""; // "Se omite" already says why
            var why = ctx.System == null ? null : Compatibility.Failing(Tweak, ctx.System);
            if (MissingUpdate is string m) return UpdateText(m);
            if (why == null) return loc.Text(Tweak.Id == "cpu-idle-off" ? "Why.hot" : Tweak.Changes?.Any(c => c.Feature != null) == true ? "Why.feature" : "Why.missing"); // the PC meets the conditions: what it changes is not here
            if (why == "windows")
            {
                var min = Tweak.Windows.Min ?? 0;
                if (ctx.System.Build >= min) return string.Format(loc.Text("Why.windowsMax"), Tweak.Windows.Max);
                return string.Format(loc.Text("Why.windows"), min == 26100 ? "Windows 11 24H2" : min == 22621 ? "Windows 11 22H2" : min == 22000 ? "Windows 11" : "Windows (" + min + ")");
            }
            var ram = Compatibility.RamMin.Match(why);
            return ram.Success ? string.Format(loc.Text("Why.ram"), ram.Groups[1].Value) : loc.Text("Why." + why);
        }

        void OpenFirstSource()
        {
            // Only web links from the catalog; anything else is ignored.
            if (Uri.TryCreate(Tweak.Sources[0], UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttps || u.Scheme == Uri.UriSchemeHttp))
                Open(u.AbsoluteUri);
        }

        void Open(string address)
        {
            try { Process.Start(new ProcessStartInfo(address) { UseShellExecute = true })?.Dispose(); }
            catch (Exception e) { ctx.Log?.Invoke("error | open | " + Tweak.Id + " | " + e.Message); }
        }
    }
}
