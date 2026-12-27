using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Analysis;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Engine;
using OpTicX.Engine.Power;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.App.ViewModels
{
    /// <summary>«Buscar los mejores valores»: tries the processor's power settings on this PC and keeps what measures faster.</summary>
    public class TunerViewModel : ObservableObject
    {
        readonly CliContext ctx;
        readonly OperationRunner runner;
        readonly Localizer loc;
        readonly IPowerSettingsReader reader;
        readonly Func<string, bool> confirm;
        readonly Func<bool> onBattery;
        readonly Action applied;
        readonly RelayCommand start, stop, undo;
        TuneResult result;
        string message;
        volatile bool cancelled;
        bool running;

        public TunerViewModel(CliContext ctx, IPowerSettingsReader reader, OperationRunner runner, Localizer loc, Func<string, bool> confirm, Func<bool> onBattery, Action applied)
        {
            this.ctx = ctx; this.reader = reader; this.runner = runner; this.loc = loc; this.confirm = confirm; this.onBattery = onBattery; this.applied = applied;
            start = new RelayCommand(_ => Current = StartAsync(), _ => !runner.IsBusy);
            stop = new RelayCommand(_ => cancelled = true, _ => running);
            undo = new RelayCommand(_ => Current = UndoAsync(), _ => !runner.IsBusy && CanUndo);
            runner.Closing += () => cancelled = true; // it puts back what it was trying
            runner.PropertyChanged += (s, e) => { start.RaiseCanExecuteChanged(); undo.RaiseCanExecuteChanged(); };
            loc.LanguageChanged += (s, e) => { message = null; RaiseAll(); };
        }

        /// <summary>Replaced in tests.</summary>
        public Func<Func<bool>, CpuScore> Bench = CpuBench.Run;
        public Func<double?> CpuTemp;

        public ICommand Start => start;
        public ICommand Stop => stop;
        public ICommand Undo => undo;
        /// <summary>The last piece of work, so tests can wait for it.</summary>
        public Task Current { get; private set; } = Task.FromResult(0);
        public bool IsRunning { get => running; private set { if (Set(ref running, value)) { Raise(nameof(IsIdle)); stop.RaiseCanExecuteChanged(); } } }
        public bool IsIdle => !running;
        public bool CanUndo => result != null && result.Changes.Count > 0;
        public string Message { get => message ?? loc.Text("Tune.Intro"); private set { message = value; Raise(nameof(Message)); } }

        /// <summary>What changed and how much each part of the test moved.</summary>
        public IReadOnlyList<string> Lines
        {
            get
            {
                var r = result;
                if (r == null || r.Stop != TuneStop.None) return new string[0];
                var l = r.Changes.Select(c => c.Setting.Name + ": " + PowerSettingRowViewModel.ValueText(c.Setting, c.From) + " → " + PowerSettingRowViewModel.ValueText(c.Setting, c.To)).ToList();
                if (r.After != null && r.Changes.Count > 0)
                    l.Add(string.Format(loc.Text("Tune.Parts"), P(r.After.All, r.Before.All), P(r.After.One, r.Before.One), P(r.After.Burst, r.Before.Burst)));
                return l;
            }
        }

        static string P(double now, double before) => ((now / before - 1) * 100).ToString("+0.0;-0.0;0.0", CultureInfo.CurrentCulture) + " %";
        void RaiseAll() { foreach (var n in new[] { nameof(Message), nameof(Lines), nameof(CanUndo) }) Raise(n); undo.RaiseCanExecuteChanged(); }

        IChange ChangeOf(PowerSettingInfo s) => new PowerSettingChange(new PowerSettingSpec { Scheme = PowerBackupKeys.SchemeName(s.Scheme), Subgroup = s.SubgroupGuid, Setting = s.SettingGuid, Mode = "ac" }, ctx.Commands);

        async Task StartAsync()
        {
            if (runner.IsBusy) return;
            if (onBattery()) { Message = loc.Text("Analysis.Battery"); return; }
            if (confirm != null && !confirm(loc.Text("Tune.Confirm"))) return;
            cancelled = false; result = null; RaiseAll(); IsRunning = true;
            Message = loc.Text("Tune.Starting");
            TuneResult r = null; Exception error = null;
            await runner.RunAsync(() =>
            {
                try { r = Search(); } catch (Exception e) { error = e; ctx.Log?.Invoke("error | tune | " + e.Message); }
            });
            IsRunning = false;
            result = r;
            message = error != null ? string.Format(loc.Text("Tool.Failed"), error.Message)
                : r == null ? loc.Text("Tune.NoSettings")
                : r.Stop != TuneStop.None ? loc.Text("Tune.Stop." + r.Stop)
                : string.Format(loc.Text(r.Changes.Count > 0 ? "Tune.Better" : r.Noisy ? "Tune.Noisy" : "Tune.Same"), r.Tested, (r.Changes.Count > 0 ? r.Gain : r.Margin).ToString("0.0", CultureInfo.CurrentCulture));
            RaiseAll();
            if (r != null) applied?.Invoke();
        }

        TuneResult Search()
        {
            var settings = reader.ReadAll(out _);
            // Values OpTicX had already changed keep their saved original; the others go back without leaving one behind.
            var saved = new HashSet<string>(settings.Where(s => ctx.Engine.TryGetSaved(ChangeOf(s), out _)).Select(s => s.SettingGuid));
            var touched = new HashSet<PowerSettingInfo>();
            OpTicX.Engine.SystemAccess.WindowsSensors own = null;
            if (CpuTemp == null) { own = new OpTicX.Engine.SystemAccess.WindowsSensors(); CpuTemp = () => own.Read().CpuTempC; }
            var checkedAt = DateTime.MinValue; var why = TuneStop.None;
            TuneStop Check()
            {
                if (cancelled) return TuneStop.Cancelled;
                // Once hot it stays stopped, even if it cools down meanwhile.
                if (why != TuneStop.None || DateTime.UtcNow - checkedAt < TimeSpan.FromSeconds(1)) return why;
                checkedAt = DateTime.UtcNow;
                return why = onBattery() ? TuneStop.Unplugged : CpuTemp() >= ThermalRules.CpuStopC ? TuneStop.TooHot : TuneStop.None;
            }
            try
            {
                var tuner = new CpuTuner((s, v) => { touched.Add(s); ctx.Engine.SetValue(ChangeOf(s), v.ToString(CultureInfo.InvariantCulture), "tune"); }, () => Bench(() => Check() != TuneStop.None), Check);
                var r = tuner.Run(settings, (done, total) => Message = string.Format(loc.Text("Tune.Progress"), Math.Min(done + 1, total), total));
                if (r.Tested > 0 || r.Stop != TuneStop.None)
                {
                    foreach (var s in touched.Where(s => !saved.Contains(s.SettingGuid) && r.Changes.All(c => c.Setting != s))) ctx.Engine.RevertValue(ChangeOf(s), "tune");
                    if (r.Changes.Count > 0) Remember(r.Changes.Select(c => c.Setting.SettingGuid + "=" + c.To));
                    ctx.Log?.Invoke("tune | " + r.Stop + " | tested " + r.Tested + " | gain " + r.Gain.ToString("0.0", CultureInfo.InvariantCulture) + " | margin " + r.Margin.ToString("0.0", CultureInfo.InvariantCulture));
                    return r;
                }
                return null; // this PC has none of these settings
            }
            finally { if (own != null) { CpuTemp = null; own.Dispose(); } }
        }

        async Task UndoAsync()
        {
            var r = result;
            if (r == null || runner.IsBusy) return;
            Exception error = null;
            await runner.RunAsync(() =>
            {
                try { foreach (var c in r.Changes) ctx.Engine.SetValue(ChangeOf(c.Setting), c.From.ToString(CultureInfo.InvariantCulture), "tune"); Remember(new string[0]); }
                catch (Exception e) { error = e; ctx.Log?.Invoke("error | tune | " + e.Message); }
            });
            if (error == null) result = null;
            message = error == null ? loc.Text("Tune.Undone") : string.Format(loc.Text("Tool.Failed"), error.Message);
            RaiseAll(); applied?.Invoke();
        }

        // ---- measured values, so the list does not call «improvable» what this PC proved to be better.

        void Remember(IEnumerable<string> lines)
        {
            if (ctx.TunedFile == null) return;
            ctx.EnsureDataDir?.Invoke(Path.GetDirectoryName(ctx.TunedFile));
            SafeFile.WriteLines(ctx.TunedFile, lines);
        }

        public static IReadOnlyDictionary<string, uint> Tuned(CliContext ctx)
        {
            var d = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (ctx.TunedFile != null && File.Exists(ctx.TunedFile))
                    foreach (var p in File.ReadAllLines(ctx.TunedFile).Select(l => l.Split('='))) if (p.Length == 2 && uint.TryParse(p[1], NumberStyles.None, CultureInfo.InvariantCulture, out var v)) d[p[0]] = v;
            }
            catch (IOException) { }
            return d;
        }
    }
}
