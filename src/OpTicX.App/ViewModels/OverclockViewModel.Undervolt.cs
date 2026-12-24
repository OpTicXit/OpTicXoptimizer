using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Overclock;
using OpTicX.Engine.Overclock.Macm;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.App.ViewModels
{
    public class UndervoltRow { public string Name { get; set; } public string Before { get; set; } public string After { get; set; } }

    // «Undervolt automático»: measures this very card and finds the least voltage it needs for the clock it holds.
    public partial class OverclockViewModel
    {
        const string UndervoltPreset = "Undervolt";
        RelayCommand undervoltStart, undervoltStop;
        bool undervolting;
        volatile bool undervoltCancelled;
        string undervoltText;
        IReadOnlyList<UndervoltRow> undervoltRows = new UndervoltRow[0];

        /// <summary>Replaced in tests.</summary>
        public Func<GpuSample> UndervoltSample;
        public Action<int> UndervoltSleep;
        /// <summary>The last one, so tests can wait for it.</summary>
        public Task Undervolt { get; private set; } = Task.CompletedTask;

        public ICommand UndervoltStart => undervoltStart ?? (undervoltStart = new RelayCommand(_ => Undervolt = UndervoltAsync(), _ => CanUndervolt));
        public ICommand UndervoltStop => undervoltStop ?? (undervoltStop = new RelayCommand(_ => undervoltCancelled = true, _ => undervolting));
        bool CanUndervolt => CanSearch && testing == null && HasCurve;
        public bool IsUndervolting { get => undervolting; private set { if (Set(ref undervolting, value)) { Raise(nameof(IsNotUndervolting)); undervoltStop?.RaiseCanExecuteChanged(); } } }
        public bool IsNotUndervolting => !undervolting;
        public string UndervoltText { get => undervoltText ?? loc.Text("Undervolt.Intro"); private set { undervoltText = value; Raise(nameof(UndervoltText)); } }
        public IReadOnlyList<UndervoltRow> UndervoltRows { get => undervoltRows; private set { if (Set(ref undervoltRows, value)) Raise(nameof(HasUndervoltRows)); } }
        public bool HasUndervoltRows => undervoltRows.Count > 0;

        async Task UndervoltAsync()
        {
            var g = selectedGpu;
            if (!CanUndervolt) return;
            if (onBattery()) { UndervoltText = loc.Text("Tune.Battery"); return; }
            if (scan.Startup == StartupApply.On) { UndervoltText = loc.Text("Overclock.Startup.On"); return; }
            if (confirm == null || !confirm(loc.Text("Undervolt.Confirm"))) return;
            undervoltCancelled = false; IsUndervolting = true; UndervoltRows = new UndervoltRow[0]; UndervoltText = loc.Text("Undervolt.Phase.Warm");
            UndervoltResult r = null; Exception error = null; var label = SelectedGpuOption?.Label; var saved = true;
            await runner.RunAsync(() =>
            {
                try
                {
                    if (ReadStartup(scan.Exe) == StartupApply.On) return;
                    r = RunUndervolt(g, label);
                    if (r.Kept && ctx.GpuPresets != null) saved = ctx.GpuPresets.Save(new GpuPreset { GpuId = g.GpuId, Name = UndervoltPreset, Values = new Dictionary<string, int>(r.Settings.Values), Curve = r.Settings.Curve.ToList() });
                }
                catch (Exception e) { error = e; ctx.Log?.Invoke("error | undervolt | " + e.Message); }
            });
            IsUndervolting = false;
            await AnalyzeAsync(false); RenderTune(true);
            var n = CultureInfo.CurrentCulture;
            if (r?.Before != null) UndervoltRows = Compare(r);
            UndervoltText = error != null && r == null ? string.Format(loc.Text("Tool.Failed"), error.Message)
                : r == null ? loc.Text("Overclock.Startup.On")
                : !r.Restored ? loc.Text("GpuSearch.NotRestored")
                : r.Stop != Engine.Overclock.UndervoltStop.None ? loc.Text("Undervolt.Stop." + r.Stop)
                : !r.Kept ? loc.Text("Undervolt.Same")
                : string.Format(loc.Text("Undervolt.Done"), (r.Khz / 1000).ToString(n), Mv(r.FromUv), Mv(r.ToUv)) + " " + loc.Text(saved ? "Undervolt.Saved" : "Presets.Full");
        }

        // ---- is a saved curve still on? It goes with every restart.
        string undervoltState; GpuPreset lostUndervolt;
        RelayCommand undervoltAgain;
        /// <summary>Null = the driver does not say, or there is nothing saved to compare with.</summary>
        public string UndervoltState { get => undervoltState; private set { if (Set(ref undervoltState, value)) Raise(nameof(HasUndervoltState)); } }
        public bool HasUndervoltState => undervoltState != null;
        public bool IsUndervoltLost => lostUndervolt != null;
        public ICommand UndervoltAgain => undervoltAgain ?? (undervoltAgain = new RelayCommand(_ => { var p = lostUndervolt; if (p != null) { var __ = ApplyPresetAsync(p); } }, _ => lostUndervolt != null && testing == null && !runner.IsBusy));

        void RenderUndervoltState(MacmGpu g)
        {
            int[] now = null;
            if (g != null) scan?.DriverCurves.TryGetValue(g.GpuId, out now);
            var saved = now == null || ctx.GpuPresets == null ? new List<GpuPreset>() : ctx.GpuPresets.For(g.GpuId).Where(p => UndervoltCheck.IsOn(now, p.Curve) != null).ToList();
            var on = saved.FirstOrDefault(p => UndervoltCheck.IsOn(now, p.Curve) == true);
            // A curve that is none of the saved ones is the user's own business.
            lostUndervolt = on != null || !UndervoltCheck.Factory(now) ? null : saved.FirstOrDefault(p => p.Name == UndervoltPreset) ?? saved.FirstOrDefault();
            UndervoltState = on != null ? string.Format(loc.Text("Undervolt.State.On"), on.Name) : lostUndervolt != null ? string.Format(loc.Text("Undervolt.State.Lost"), lostUndervolt.Name) : null;
            if (lostUndervolt != null && !undervolting) { UndervoltText = null; UndervoltRows = new UndervoltRow[0]; } // the last result says it is on
            Raise(nameof(IsUndervoltLost)); undervoltAgain?.RaiseCanExecuteChanged();
        }

        static string Mv(int uv) => Math.Round(uv / 1000.0).ToString("0", CultureInfo.CurrentCulture);

        List<UndervoltRow> Compare(UndervoltResult r)
        {
            var l = new List<UndervoltRow>(); GpuSample a = r.Before, b = r.After;
            string N(double v, string unit) => v.ToString("0", CultureInfo.CurrentCulture) + " " + unit;
            void Add(string key, double? before, double? after, string unit) { if (before > 0) l.Add(new UndervoltRow { Name = loc.Text(key), Before = N(before.Value, unit), After = after > 0 ? N(after.Value, unit) : "" }); }
            Add("GpuLive.Core", a.Mhz, b?.Mhz, "MHz"); Add("GpuLive.Voltage", r.FromUv / 1000.0, b == null ? (double?)null : r.ToUv / 1000.0, "mV");
            Add("GpuLive.Temp", a.TempC, b?.TempC, "°C"); Add("GpuLive.Power", a.PowerW, b?.PowerW, "W");
            if (b != null && a.Work > 0) l.Add(new UndervoltRow { Name = loc.Text("Undervolt.Work"), Before = "100 %", After = (b.Work / a.Work * 100).ToString("0.0", CultureInfo.CurrentCulture) + " %" });
            if (a.HeldBackBy != null) l.Add(new UndervoltRow { Name = loc.Text("GpuLive.Held"), Before = loc.Text("GpuLive.Held." + HeldBy(a.HeldBackBy.Value)), After = b?.HeldBackBy == null ? "" : loc.Text("GpuLive.Held." + HeldBy(b.HeldBackBy.Value)) });
            return l;
        }

        UndervoltResult RunUndervolt(MacmGpu g, string label)
        {
            WindowsSensors own = null; var sample = UndervoltSample;
            if (sample == null)
            {
                own = new WindowsSensors();
                sample = () =>
                {
                    var s = own.Read(); var x = SensorsOf(s.Gpus, g.GpuId, label);
                    if (x == null) return null;
                    var mv = AfterburnerMonitoring.Gpu(s.Afterburner, g.Index, AfterburnerMonitoring.GpuVoltage);
                    return new GpuSample { Mhz = x.CoreMhz, TempC = x.TempC, PowerW = x.PowerW, HeldBackBy = x.HeldBackBy, Mv = mv >= 100 ? mv : null };
                };
            }
            MacmGpu Read(bool again)
            {
                var ok = again && ctx.Macm.RefreshCurve(TimeSpan.FromSeconds(2)); var s = ctx.Macm.Read();
                if (s.State != MacmState.Ready) return null;
                ctx.GpuStepper.SettleCurves(s, ok, id => id == lockRangeOf ? lockRange?.CoreMax * 1000 : null);
                return s.Gpus.FirstOrDefault(x => x.GpuId == g.GpuId);
            }
            UndervoltStop Check() => undervoltCancelled ? Engine.Overclock.UndervoltStop.Cancelled : onBattery() ? Engine.Overclock.UndervoltStop.Unplugged : Engine.Overclock.UndervoltStop.None;
            var held = lockRangeOf == g.GpuId && ctx.GpuLocks != null ? ctx.GpuLocks.Now(g.GpuId, lockRange) : null;
            // Only the clocks: a power limit of the user's is a limit of this PC like any other.
            var free = held == null ? null : GpuLocks.Factory(lockRange).Where(kv => kv.Key != GpuLocks.Power && held[kv.Key] != kv.Value).ToDictionary(kv => kv.Key, kv => kv.Value);
            try
            {
                var u = new GpuUndervolt(ctx.GpuStepper, () => OpenBench(g.GpuId), Read, sample, Check, s => ctx.Log?.Invoke(s), UndervoltSleep);
                if (free?.Count > 0)
                {
                    u.LetGo = () => { var e = ctx.GpuLocks.Apply(g.GpuId, lockRange, free); if (e != null) throw new InvalidOperationException(string.Format(loc.Text("Tune.LockFailed"), e)); };
                    u.HoldAgain = () => ctx.GpuLocks.Apply(g.GpuId, lockRange, free.Keys.ToDictionary(k => k, k => held[k]));
                }
                return u.Run((phase, uv, khz) => UndervoltText = string.Format(loc.Text("Undervolt.Phase." + phase), khz / 1000, Mv(uv)));
            }
            finally { own?.Dispose(); }
        }
    }
}
