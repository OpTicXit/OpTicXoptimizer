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
        readonly Func<PowerSettingInfo, PowerSettingInfo> reread;
        readonly Action changed;
        string errorMessage;

        public PowerSettingRowViewModel(PowerSettingInfo info, PowerNote note, CliContext ctx, OperationRunner runner, Localizer loc,
            Func<PowerSettingInfo, PowerSettingInfo> reread, Action changed)
        {
            Info = info; this.note = note; this.ctx = ctx; this.runner = runner; this.loc = loc; this.reread = reread; this.changed = changed;
            var resetAc = new RelayCommand(_ => Reset("ac", Info.AcDefault), _ => Info.AcDefault.HasValue && !runner.IsBusy);
            var resetDc = new RelayCommand(_ => Reset("dc", Info.DcDefault), _ => Info.DcDefault.HasValue && !runner.IsBusy);
            var toggle = new RelayCommand(_ => { var __ = ApplyAsync(() => ctx.Engine.SetValue(
                new PowerAttributeChange(Info.SubgroupGuid, Info.SettingGuid, ctx.Registry), Info.Hidden ? "0" : "1", Source)); }, _ => !runner.IsBusy);
            ResetAc = resetAc; ResetDc = resetDc; ToggleHidden = toggle;
            runner.PropertyChanged += (s, e) => { resetAc.RaiseCanExecuteChanged(); resetDc.RaiseCanExecuteChanged(); toggle.RaiseCanExecuteChanged(); };
            loc.LanguageChanged += (s, e) => { Raise(nameof(NoteText)); Raise(nameof(AcDefaultText)); Raise(nameof(DcDefaultText)); };
        }

        public PowerSettingInfo Info { get; private set; }
        public string Name => Info.Name;
        public string Description => Info.Description ?? "";
        public string Subgroup => string.IsNullOrEmpty(Info.SubgroupName) ? Info.SubgroupGuid : Info.SubgroupName;
        public bool HasNote => note != null;
        public string NoteText => loc.Pick(note != null ? note.Text : NoNote);
        // Raw id (low|medium|high) or null; the view maps it to a localized label.
        public string Risk => note?.Risk;
        public IReadOnlyList<PowerOption> Options => Info.Options;
        public bool IsRange => Info.Options.Count == 0;
        public bool Hidden => Info.Hidden;
        // "min - max units" for range settings.
        public string RangeText => IsRange ? (Info.Min + " - " + Info.Max + " " + Info.Units).Trim() : "";
        public string AcDefaultText => DefaultText(Info.AcDefault);
        public string DcDefaultText => DefaultText(Info.DcDefault);

        public uint Ac { get => Info.Ac; set { if (value != Info.Ac) { var _ = Change("ac", value); } else Raise(nameof(Ac)); } }
        public uint Dc { get => Info.Dc; set { if (value != Info.Dc) { var _ = Change("dc", value); } else Raise(nameof(Dc)); } }

        public ICommand ResetAc { get; }
        public ICommand ResetDc { get; }
        public ICommand ToggleHidden { get; }

        public string ErrorMessage { get => errorMessage; private set { if (Set(ref errorMessage, value)) Raise(nameof(HasError)); } }
        public bool HasError => errorMessage != null;

        string DefaultText(uint? v)
        {
            var es = loc.Language == "es";
            if (!v.HasValue) return es ? "Por defecto: desconocido" : "Default: unknown";
            var opt = Info.Options.FirstOrDefault(o => o.Value == v.Value);
            var text = opt != null ? opt.Name : (v.Value + " " + Info.Units).Trim();
            return (es ? "Por defecto: " : "Default: ") + text;
        }

        PowerSettingChange PowerChange(string mode) => new PowerSettingChange(
            new PowerSettingSpec { Subgroup = Info.SubgroupGuid, Setting = Info.SettingGuid, Mode = mode }, ctx.Commands);

        Task Change(string mode, uint value)
        {
            if (IsRange && ((Info.Min.HasValue && value < Info.Min.Value) || (Info.Max.HasValue && value > Info.Max.Value)))
            {
                ErrorMessage = (loc.Language == "es" ? "Fuera de rango: " : "Out of range: ") + RangeText;
                Raise(mode == "ac" ? nameof(Ac) : nameof(Dc));
                return Task.CompletedTask;
            }
            return ApplyAsync(() => ctx.Engine.SetValue(PowerChange(mode), value.ToString(CultureInfo.InvariantCulture), Source));
        }

        void Reset(string mode, uint? def)
        {
            if (!def.HasValue) return;
            var _ = ApplyAsync(() => ctx.Engine.ResetValue(PowerChange(mode), def.Value.ToString(CultureInfo.InvariantCulture), Source));
        }

        // Runs through the shared runner; the row is re-read in the same operation and applied here after the await (UI thread).
        // A failure only marks this row.
        async Task ApplyAsync(Action work)
        {
            if (runner.IsBusy) { RaiseValues(); return; }
            string error = null;
            PowerSettingInfo fresh = null;
            try
            {
                await runner.RunAsync(() =>
                {
                    try { work(); }
                    finally { try { fresh = reread(Info); } catch (Exception) { } }
                });
            }
            catch (Exception e)
            {
                ctx.Log?.Invoke("error | power " + Info.SettingGuid + " | " + e.Message);
                error = e.Message;
            }
            if (fresh != null) Info = fresh;
            ErrorMessage = error;
            RaiseValues();
            changed?.Invoke();
        }

        void RaiseValues()
        {
            foreach (var n in new[] { nameof(Ac), nameof(Dc), nameof(Hidden), nameof(AcDefaultText), nameof(DcDefaultText) }) Raise(n);
        }
    }
}
