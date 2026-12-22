using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Engine;
using OpTicX.Engine.Power;

namespace OpTicX.App.ViewModels
{
    public class PowerSettingRowViewModel : ObservableObject
    {
        const string Source = "power-screen";
        static readonly LocalizedText NoNote = new LocalizedText
        {
            Es = "Sin nota de OpTicX: cámbialo bajo tu responsabilidad",
            En = "No OpTicX note: change it at your own risk",
        };

        readonly CliContext ctx;
        readonly OperationRunner runner;
        readonly Localizer loc;
        readonly PowerNote note;
        readonly Action hiddenChanged;
        readonly RelayCommand resetAc, resetDc, toggle, useBest;
        readonly uint? best;
        string errorMessage;
        uint ac, dc;
        bool hidden;

        public PowerSettingRowViewModel(PowerSettingInfo info, PowerNote note, CliContext ctx, OperationRunner runner, Localizer loc,
            Action hiddenChanged, uint? tuned = null)
        {
            Info = info; this.note = note; this.ctx = ctx; this.runner = runner; this.loc = loc; this.hiddenChanged = hiddenChanged;
            ac = info.Ac; dc = info.Dc; hidden = info.Hidden;
            // What this PC measured as best beats the general recommendation.
            IsTuned = tuned.HasValue;
            best = tuned ?? (note?.Apply != null && PowerRecommendations.Accepts(info, note.Apply.Ac) ? note.Apply.Ac : (uint?)null);
            useBest = new RelayCommand(_ => { Ac = best.Value; }, _ => CanImprove && !runner.IsBusy);
            resetAc = new RelayCommand(_ => Reset("ac", Info.AcDefault), _ => Info.AcDefault.HasValue && !runner.IsBusy);
            resetDc = new RelayCommand(_ => Reset("dc", Info.DcDefault), _ => Info.DcDefault.HasValue && !runner.IsBusy);
            toggle = new RelayCommand(_ => { var __ = ToggleAsync(); }, _ => !runner.IsBusy);
        }

        // Called by PowerViewModel for the current rows only (rows do not subscribe to the long-lived runner/localizer).
        public void OnRunnerBusyChanged() { resetAc.RaiseCanExecuteChanged(); resetDc.RaiseCanExecuteChanged(); toggle.RaiseCanExecuteChanged(); useBest.RaiseCanExecuteChanged(); }
        public void OnLanguageChanged()
        {
            foreach (var n in new[] { nameof(NoteText), nameof(RecommendedText), nameof(StateText), nameof(UseBestText), nameof(AcDefaultText), nameof(DcDefaultText) }) Raise(n);
        }

        /// <summary>"good" = plugged in, it has the best value known for this PC; "improve" = it does not; "neutral" = it does not change performance.</summary>
        public string State => !best.HasValue ? "neutral" : ac == best ? "good" : "improve";
        public bool IsTuned { get; }
        public bool CanImprove => State == "improve";
        public string StateText => loc.Text("Power.State." + (State == "good" && IsTuned ? "tuned" : State));
        public string UseBestText => best.HasValue ? string.Format(loc.Text("Power.UseBest"), ValueText(Info, best.Value)) : "";
        public ICommand UseBest => useBest;

        public PowerSettingInfo Info { get; }
        public string Name => Info.Name;
        public string Description => Info.Description ?? "";
        public string Subgroup => string.IsNullOrEmpty(Info.SubgroupName) ? Info.SubgroupGuid : Info.SubgroupName;
        public bool HasNote => note != null;
        // The setting has a value «Aplicar valores recomendados» may write.
        public bool HasRecommendation => note?.Apply != null;
        public string NoteText => loc.Pick(note != null ? note.Text : NoNote);
        public string RecommendedText => note?.Recommended == null ? "" : string.Format(loc.Text("Power.Recommended", "Recomendado: {0}", "Recommended: {0}"), loc.Pick(note.Recommended));
        // Raw id (low|medium|high) or null; the view maps it to a localized label.
        public string Risk => note?.Risk;
        public IReadOnlyList<PowerOption> Options => Info.Options;
        public string Units => IsRange ? Info.Units : "";
        public bool IsRange => Info.Options.Count == 0;
        public bool Hidden => hidden;
        // "min - max units" for range settings.
        public string RangeText => IsRange ? (Info.Min + " - " + Info.Max + " " + Info.Units).Trim() : "";
        public string AcDefaultText => DefaultText(Info.AcDefault);
        public string DcDefaultText => DefaultText(Info.DcDefault);

        public uint Ac { get => ac; set { if (value != ac) { var _ = Change("ac", value); } else Raise(nameof(Ac)); } }
        public uint Dc { get => dc; set { if (value != dc) { var _ = Change("dc", value); } else Raise(nameof(Dc)); } }

        public ICommand ResetAc => resetAc;
        public ICommand ResetDc => resetDc;
        public ICommand ToggleHidden => toggle;

        public string ErrorMessage { get => errorMessage; private set { if (Set(ref errorMessage, value)) Raise(nameof(HasError)); } }
        public bool HasError => errorMessage != null;

        string DefaultText(uint? v)
        {
            if (!v.HasValue) return loc.Text("Power.Default.Unknown", "Por defecto: desconocido", "Default: unknown");
            return string.Format(loc.Text("Power.Default.Value", "Por defecto: {0}", "Default: {0}"), ValueText(Info, v.Value));
        }

        // An option's name, or the number with its units.
        public static string ValueText(PowerSettingInfo info, uint v)
        {
            var opt = info.Options.FirstOrDefault(o => o.Value == v);
            return opt != null ? opt.Name : (v + " " + info.Units).Trim();
        }

        PowerSettingChange PowerChange(string mode) => new PowerSettingChange(
            new PowerSettingSpec { Scheme = PowerBackupKeys.SchemeName(Info.Scheme), Subgroup = Info.SubgroupGuid, Setting = Info.SettingGuid, Mode = mode }, ctx.Commands);

        Task Change(string mode, uint value)
        {
            if (IsRange && ((Info.Min.HasValue && value < Info.Min.Value) || (Info.Max.HasValue && value > Info.Max.Value)))
            {
                ErrorMessage = string.Format(loc.Text("Power.OutOfRange", "Fuera de rango: {0}", "Out of range: {0}"), RangeText);
                Raise(mode == "ac" ? nameof(Ac) : nameof(Dc));
                return Task.CompletedTask;
            }
            return ApplyAsync(() => ctx.Engine.SetValue(PowerChange(mode), value.ToString(CultureInfo.InvariantCulture), Source), () => Store(mode, value));
        }

        void Reset(string mode, uint? def)
        {
            if (!def.HasValue) return;
            var _ = ApplyAsync(() => ctx.Engine.ResetValue(PowerChange(mode), def.Value.ToString(CultureInfo.InvariantCulture), Source), () => Store(mode, def.Value));
        }

        void Store(string mode, uint value) { if (mode == "ac") ac = value; else dc = value; }

        Task ToggleAsync()
        {
            var next = !hidden;
            return ApplyAsync(() => ctx.Engine.SetValue(
                new PowerAttributeChange(Info.SubgroupGuid, Info.SettingGuid, ctx.Registry), next ? "1" : "0", Source),
                () => { hidden = next; hiddenChanged?.Invoke(); });
        }

        // Runs through the shared runner. After the await (UI thread) a success updates this row from what was written
        // (no re-read of the scheme); a failure keeps the old values and marks only this row.
        async Task ApplyAsync(Action work, Action onSuccess)
        {
            if (runner.IsBusy) { RaiseValues(); return; }
            string error = null;
            try { await runner.RunAsync(work); }
            catch (Exception e)
            {
                ctx.Log?.Invoke("error | power " + Info.SettingGuid + " | " + e.Message);
                error = e.Message;
            }
            if (error == null) onSuccess();
            ErrorMessage = error;
            RaiseValues();
        }

        void RaiseValues()
        {
            foreach (var n in new[] { nameof(Ac), nameof(Dc), nameof(Hidden), nameof(State), nameof(StateText), nameof(CanImprove), nameof(AcDefaultText), nameof(DcDefaultText) }) Raise(n);
            useBest.RaiseCanExecuteChanged();
        }
    }
}
