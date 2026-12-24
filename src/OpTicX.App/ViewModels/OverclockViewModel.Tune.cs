using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using OpTicX.App.Controls;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Overclock;
using OpTicX.Engine.Overclock.Macm;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.App.ViewModels
{
    /// <summary>One setting of the card with its slider and what it means.</summary>
    public class TuneRow : ObservableObject
    {
        readonly Func<TuneRow, double, string> show;
        readonly Action<TuneRow> changed;
        double value;
        public TuneRow(Func<TuneRow, double, string> show, Action<TuneRow> changed) { this.show = show; this.changed = changed; }

        public string Id { get; set; }
        public string Name { get; set; }
        public string What { get; set; }
        public string Effect { get; set; }
        public string Risk { get; set; }
        public double Min { get; set; }
        public double Max { get; set; }
        public double Step { get; set; } = 1;
        public double Factory { get; set; }
        /// <summary>What the card has now, before touching the slider.</summary>
        public double Now { get; set; }
        public bool IsSwitch { get; set; }
        public bool IsSlider => !IsSwitch;
        public string Note { get; set; } = "";
        public bool IsEnabled { get; set; } = true;
        public string MinText => show(this, Min);
        public string MaxText => show(this, Max);
        public string FactoryText { get; set; }
        public string Text => show(this, value);
        public bool IsEdited => value != Now;
        public bool IsOn { get => value > 0; set => Value = value ? 1 : 0; }
        public double Value
        {
            get => value;
            set
            {
                // In whole steps, but the ends can always be reached. Told even when nothing changed: the slider must jump back to the step.
                var v = value <= Min ? Min : value >= Max ? Max : Math.Max(Min, Math.Min(Max, Math.Round(value / Step) * Step));
                if (Set(ref this.value, v)) { Shown(); changed?.Invoke(this); } else Raise();
            }
        }
        /// <summary>Without telling the page.</summary>
        internal void Put(double v) { if (value == v) return; value = v; Raise(nameof(Value)); Shown(); }
        void Shown() { Raise(nameof(Text)); Raise(nameof(IsOn)); Raise(nameof(IsEdited)); }
    }

    public class TuneMissing { public string Name { get; set; } public string What { get; set; } public string Why { get; set; } }
    public class TunePresetRow { public string Name { get; set; } public string Values { get; set; } public ICommand Apply { get; set; } public ICommand Delete { get; set; } }
    public class LiveLine { public string Name { get; set; } public string Value { get; set; } }

    /// <summary>The settings moved by hand: sliders, the voltage/frequency curve, the fan and the settings saved with a name.</summary>
    public partial class OverclockViewModel
    {
        static readonly string[] AfterburnerIds = { "CoreBoost", "CoreClock", "MemoryBoost", "MemoryClock", "CoreVoltage", "MemoryVoltage", "AuxVoltage", "PowerLimit", "ThermalLimit" };
        static bool IsClock(string id) => id == "CoreBoost" || id == "CoreClock" || id == "MemoryBoost" || id == "MemoryClock";

        // ---- tabs ----
        string tab = "tune";
        public string Tab { get => tab; set { if (Set(ref tab, value)) foreach (var n in new[] { nameof(IsTune), nameof(IsCurve), nameof(IsLimit), nameof(IsLiveTab), nameof(IsCpuRam), nameof(IsGpuTab), nameof(ShowTuneBar) }) Raise(n); } }
        public bool IsTune => tab == "tune";
        public bool IsCurve => tab == "curve";
        public bool IsLimit => tab == "limit";
        public bool IsLiveTab => tab == "live";
        public bool IsCpuRam => tab == "cpu";
        public bool IsGpuTab => IsTune || IsCurve || IsLimit;
        public ICommand ShowTab { get; private set; }
        /// <summary>The card's box with Afterburner's state: only when there is something to do or to choose in it.</summary>
        public bool ShowGpuHead => gpuState != GpuState.Ready || GpuOptions.Count > 1;
        public bool ShowTuneBar => (IsTune || IsCurve) && !IsTesting && gpuState == GpuState.Ready && selectedGpu != null;

        // ---- sliders ----
        IReadOnlyList<TuneRow> tuneClocks = new TuneRow[0], tuneLocks = new TuneRow[0], tunePower = new TuneRow[0];
        IReadOnlyList<TuneMissing> tuneMissing = new TuneMissing[0];
        GpuClockRange lockRange; string lockRangeOf;
        readonly HashSet<string> pastAccepted = new HashSet<string>();
        public IReadOnlyList<TuneRow> TuneClocks { get => tuneClocks; private set { if (Set(ref tuneClocks, value)) Raise(nameof(HasTune)); } }
        public bool HasTune => tuneClocks.Count > 0;
        public IReadOnlyList<TuneRow> TuneLocks { get => tuneLocks; private set { if (Set(ref tuneLocks, value)) Raise(nameof(HasLocks)); } }
        public IReadOnlyList<TuneRow> TunePower { get => tunePower; private set { if (Set(ref tunePower, value)) Raise(nameof(HasTunePower)); } }
        public bool HasLocks => tuneLocks.Count > 0;
        public bool HasTunePower => tunePower.Count > 0;
        /// <summary>What this card or its driver does not let change, with what it is and why.</summary>
        public IReadOnlyList<TuneMissing> TuneMissing { get => tuneMissing; private set { if (Set(ref tuneMissing, value)) Raise(nameof(HasMissing)); } }
        public bool HasMissing => tuneMissing.Count > 0;
        IEnumerable<TuneRow> TuneRows => tuneClocks.Concat(tuneLocks).Concat(tunePower);
        TuneRow Row(string id) => TuneRows.FirstOrDefault(r => r.Id == id);

        RelayCommand applyTune, discardTune, keepTune, dropTune, flatten, curveUp, curveDown, curveAllUp, curveAllDown, clearCurve, savePreset, fanAuto, fanFixed, fanCurve;
        public ICommand ApplyTune => applyTune;
        public ICommand DiscardTune => discardTune;
        public ICommand KeepTune => keepTune;
        public ICommand DropTune => dropTune;
        public ICommand Flatten => flatten;
        public ICommand CurveUp => curveUp;
        public ICommand CurveDown => curveDown;
        public ICommand CurveAllUp => curveAllUp;
        public ICommand CurveAllDown => curveAllDown;
        public ICommand ClearCurve => clearCurve;
        public ICommand MoveCurve { get; private set; }
        public ICommand SavePreset => savePreset;

        void InitTune()
        {
            ShowTab = new RelayCommand(p => Tab = (string)p);
            runner.Closing += () => searchCancelled = undervoltCancelled = true; // both put back what they were trying
            bool Free() => gpuState == GpuState.Ready && selectedGpu != null && !runner.IsBusy && testing == null;
            applyTune = new RelayCommand(_ => TuneEnd = ApplyTuneAsync(), _ => Free() && HasEdits && stepMode != StepMode.Testing);
            discardTune = new RelayCommand(_ => RenderTune(true), _ => Free() && HasEdits);
            keepTune = new RelayCommand(_ => { if (testing != null) ctx.Log?.Invoke("overclock | " + testing.Gpu.GpuId + " | custom | kept by the user"); testing = null; TuneTestText = ""; Summary = loc.Text("Tune.Kept"); RenderTune(true); });
            dropTune = new RelayCommand(_ => { var __ = DropTuneAsync(); }, _ => testing != null);
            bool Curved() => Free() && curveTarget.Length > 0;
            bool Point() => Curved() && selectedPoint >= 0 && selectedPoint < curveTarget.Length;
            flatten = new RelayCommand(_ => SetCurve(GpuCurve.Flatten(curveTarget, selectedPoint)), _ => Point());
            curveUp = new RelayCommand(_ => SetCurve(GpuCurve.Move(curveTarget, selectedPoint, curveTarget[selectedPoint] + 15000)), _ => Point());
            curveDown = new RelayCommand(_ => SetCurve(GpuCurve.Move(curveTarget, selectedPoint, curveTarget[selectedPoint] - 15000)), _ => Point());
            curveAllUp = new RelayCommand(_ => SetCurve(GpuCurve.Shift(curveTarget, 15000)), _ => Curved());
            curveAllDown = new RelayCommand(_ => SetCurve(GpuCurve.Shift(curveTarget, -15000)), _ => Curved());
            clearCurve = new RelayCommand(_ => SetCurve(GpuCurve.Factory(selectedGpu.Curve)), _ => Curved() && !curveTarget.SequenceEqual(GpuCurve.Factory(selectedGpu.Curve)));
            MoveCurve = new RelayCommand(p => { var m = (CurveMove)p; SetCurve(GpuCurve.Move(curveTarget, m.Index, (int)Math.Round(m.Y) * 1000)); }, _ => Curved());
            savePreset = new RelayCommand(_ => SavePreset_(), _ => gpuState == GpuState.Ready && selectedGpu != null && ctx.GpuPresets != null && !string.IsNullOrWhiteSpace(presetName));
            fanAuto = new RelayCommand(_ => { var __ = SetFanAsync("auto"); }, _ => Free());
            fanFixed = new RelayCommand(_ => { var __ = SetFanAsync("fixed"); }, _ => Free());
            fanCurve = new RelayCommand(_ => { var __ = SetFanAsync("curve"); }, _ => Free() && ctx.GpuFan != null);
            MoveFan = new RelayCommand(p => MoveFanPoint((CurveMove)p), _ => ctx.GpuFan != null);
        }

        void RaiseTune()
        {
            if (applyTune == null) return;
            foreach (var c in new[] { applyTune, discardTune, dropTune, flatten, curveUp, curveDown, curveAllUp, curveAllDown, clearCurve, savePreset, fanAuto, fanFixed, fanCurve }) c.RaiseCanExecuteChanged();
            undervoltAgain?.RaiseCanExecuteChanged();
            undervoltStart?.RaiseCanExecuteChanged();
            Raise(nameof(HasEdits)); Raise(nameof(TuneState));
        }

        public bool HasEdits => curveEdited || TuneRows.Any(r => r.IsEdited);
        public string TuneState => loc.Text(HasEdits ? "Tune.Pending" : "Tune.NoChanges");

        string ShowValue(TuneRow r, double v)
        {
            var n = v.ToString("0", CultureInfo.CurrentCulture).Replace('-', '−'); var plus = v > 0 ? "+" : "";
            switch (r.Id)
            {
                case "CoreBoost": case "MemoryBoost": return plus + n + " MHz";
                case "CoreVoltage": case "MemoryVoltage": case "AuxVoltage": return plus + n + (r.Min == 0 && r.Max == 100 ? " %" : " mV"); // since Pascal, Afterburner gives a share of what NVIDIA allows
                case "PowerLimit": return n + " %";
                case "ThermalLimit": return n + " °C";
                case GpuLocks.Power: return n + " W";
                case GpuLocks.CoreMin: return v <= r.Min ? loc.Text("Tune.Free") : n + " MHz";
                case GpuLocks.CoreMax: return v >= r.Max ? loc.Text("Tune.Free") : n + " MHz";
                case GpuLocks.Memory: return loc.Text(v > 0 ? "Tune.AlwaysMax" : "Tune.Auto");
                default: return n + " MHz";
            }
        }

        TuneRow MakeRow(string id, double min, double max, double factory, double now, double step)
        {
            var r = new TuneRow(ShowValue, RowChanged)
            {
                Id = id, Name = loc.Text(AfterburnerIds.Contains(id) && !id.EndsWith("Voltage") ? "Overclock.Control." + id : "Tune." + id), What = loc.Text("Tune." + Words(id) + ".What"),
                Effect = loc.Text("Tune." + Words(id) + ".Effect"), Risk = loc.Text("Tune." + Words(id) + ".Risk"), Min = min, Max = max, Factory = factory, Now = now, Step = step, IsSwitch = id == GpuLocks.Memory,
            };
            r.FactoryText = string.Format(loc.Text("Tune.Factory"), ShowValue(r, factory));
            r.Put(now);
            return r;
        }
        // A plain clock means the same as its offset, only written as the whole clock.
        static string Words(string id) => id == "CoreClock" ? "CoreBoost" : id == "MemoryClock" ? "MemoryBoost" : id;

        /// <summary>Every row again from what the card has. Without <paramref name="drop"/>, what the user has moved and not applied yet stays.</summary>
        void RenderTune(bool drop = false)
        {
            var g = selectedGpu; var ready = g != null && gpuState == GpuState.Ready;
            var moved = drop || !ready || tuneOf != g.GpuId ? new Dictionary<string, double>() : TuneRows.Where(r => r.IsEdited).ToDictionary(r => r.Id, r => r.Value);
            var keepCurve = !drop && ready && tuneOf == g.GpuId && curveEdited ? curveTarget : null;
            tuneOf = g?.GpuId;
            var clocks = new List<TuneRow>(); var locks = new List<TuneRow>(); var power = new List<TuneRow>(); var missing = new List<TuneMissing>();
            if (ready)
            {
                void Missing(string id, string why) => missing.Add(new TuneMissing { Name = loc.Text(id == "PowerLimit" || id == "ThermalLimit" || id == "CoreBoost" || id == "MemoryBoost" ? "Overclock.Control." + id : "Tune." + id), What = loc.Text("Tune." + id + ".What"), Why = loc.Text("Tune.Why." + why) });
                foreach (var id in AfterburnerIds)
                {
                    var c = g.Control(id);
                    if (id == "CoreClock" && g.CoreBoost.Available || id == "MemoryClock" && g.MemoryBoost.Available) continue;
                    if (!c.Available || c.Max <= c.Min)
                    {
                        if (id == "CoreBoost" && !g.CoreClock.Available || id == "MemoryBoost" && !g.MemoryClock.Available || id == "PowerLimit" || id == "ThermalLimit") Missing(id, "Card");
                        if (id == "CoreVoltage") Missing(id, "Voltage");
                        continue;
                    }
                    double k = IsClock(id) ? 1000 : 1;
                    // The temperature limit only goes down.
                    var r = MakeRow(id, Math.Ceiling(c.Min / k), Math.Floor((id == "ThermalLimit" ? Math.Max(c.Default, c.Value) : c.Max) / k), Math.Round(c.Default / k), Math.Round(c.Value / k), IsClock(id) ? 5 : 1);
                    (id == "PowerLimit" || id == "ThermalLimit" ? power : clocks).Add(r);
                    if (id == "CoreBoost" && (g.CurveOn || keepCurve != null)) { r.IsEnabled = false; r.Note = loc.Text("Tune.ByCurve"); }
                }
                if (lockRange != null && lockRangeOf == g.GpuId && ctx.GpuLocks != null)
                {
                    var now = ctx.GpuLocks.Now(g.GpuId, lockRange); var f = GpuLocks.Factory(lockRange);
                    foreach (var id in GpuLocks.Keys.Where(now.ContainsKey))
                        (id == GpuLocks.Power ? power : locks).Add(MakeRow(id, id == GpuLocks.Power ? lockRange.PowerMin.Value : id == GpuLocks.Memory ? 0 : lockRange.CoreMin.Value,
                            id == GpuLocks.Power ? lockRange.PowerMax.Value : id == GpuLocks.Memory ? 1 : lockRange.CoreMax.Value, f[id], now[id], id == GpuLocks.Power || id == GpuLocks.Memory ? 1 : 15));
                }
                if (!g.Fan.Available) Missing("Fan", "Fan");
                if (g.Curve.Count == 0) Missing("Curve", "Curve");
                if (g.GpuId.StartsWith("VEN_10DE", StringComparison.Ordinal)) { Missing("Video", "Video"); Missing("Xbar", "Unofficial"); Missing("Sys", "Same"); Missing("Msvdd", "Same"); }
                foreach (var r in clocks.Concat(locks).Concat(power)) if (moved.TryGetValue(r.Id, out var v) && r.IsEnabled) r.Put(Math.Max(r.Min, Math.Min(r.Max, v)));
            }
            TuneClocks = clocks; TuneLocks = locks; TunePower = power; TuneMissing = missing;
            RenderCurve(ready ? g : null, keepCurve);
            RenderFan(ready ? g : null); RenderPresets(ready ? g : null); RenderUndervoltState(ready ? g : null);
            Raise(nameof(ShowTuneBar)); Raise(nameof(ShowGpuHead)); RaiseTune();
        }
        string tuneOf;

        void RowChanged(TuneRow r)
        {
            // The lowest clock never goes above the highest.
            if (r.Id == GpuLocks.CoreMin && Row(GpuLocks.CoreMax) is TuneRow top && top.Value < r.Value) top.Put(r.Value);
            if (r.Id == GpuLocks.CoreMax && Row(GpuLocks.CoreMin) is TuneRow low && low.Value > r.Value) low.Put(r.Value);
            // One offset for the whole card moves the whole curve: draw it.
            if (r.Id == "CoreBoost" && !curveEdited && selectedGpu.Curve.Count > 0) ShowCurve(GpuCurve.Shift(GpuCurve.Factory(selectedGpu.Curve), (int)r.Value * 1000));
            RaiseTune();
        }

        // ---- the voltage/frequency curve ----
        int[] curveTarget = new int[0];
        bool curveEdited;
        int selectedPoint = -1;
        IReadOnlyList<Point> curvePoints, curveFactory; Rect curveRange = Rect.Empty; Point? curveLive;
        public IReadOnlyList<Point> CurvePoints { get => curvePoints; private set => Set(ref curvePoints, value); }
        public IReadOnlyList<Point> CurveFactory { get => curveFactory; private set => Set(ref curveFactory, value); }
        public Rect CurveRange { get => curveRange; private set => Set(ref curveRange, value); }
        /// <summary>Where the card is working right now.</summary>
        public Point? CurveLive { get => curveLive; private set => Set(ref curveLive, value); }
        public bool HasCurve => curveTarget.Length > 0;
        public bool HasNoCurve => !HasCurve && gpuState == GpuState.Ready;
        public int SelectedPoint { get => selectedPoint; set { if (Set(ref selectedPoint, value)) { Raise(nameof(PointText)); RaiseTune(); } } }
        public string PointText
        {
            get
            {
                if (!HasCurve) return "";
                if (selectedPoint < 0 || selectedPoint >= curveTarget.Length) return loc.Text("Curve.Pick");
                var p = selectedGpu.Curve[selectedPoint]; var factory = p.Khz - p.OffsetKhz; var d = (curveTarget[selectedPoint] - factory) / 1000;
                return string.Format(loc.Text("Curve.Point"), (p.Uv / 1000.0).ToString("0.#", CultureInfo.CurrentCulture), curveTarget[selectedPoint] / 1000, factory / 1000, (d > 0 ? "+" : "") + d.ToString(CultureInfo.CurrentCulture).Replace('-', '−'));
            }
        }

        void RenderCurve(MacmGpu g, int[] keep)
        {
            curveEdited = false; curveTarget = new int[0]; CurveFactory = null; CurvePoints = null; CurveRange = Rect.Empty;
            if (g != null && g.Curve.Count > 0)
            {
                var factory = GpuCurve.Factory(g.Curve);
                CurveFactory = g.Curve.Select((p, i) => new Point(p.Uv / 1000.0, factory[i] / 1000.0)).ToList();
                curveEdited = keep != null && keep.Length == factory.Length;
                ShowCurve(curveEdited ? keep : g.CurveOn ? GpuCurve.Now(g.Curve) : GpuCurve.Shift(factory, (int)(Row("CoreBoost")?.Value ?? 0) * 1000));
            }
            if (curveTarget.Length > 0 && selectedPoint >= curveTarget.Length) selectedPoint = -1;
            Raise(nameof(SelectedPoint)); Raise(nameof(HasCurve)); Raise(nameof(HasNoCurve)); Raise(nameof(PointText));
        }

        void SetCurve(int[] target)
        {
            var g = selectedGpu; var factory = GpuCurve.Factory(g.Curve); var c = g.CoreBoost;
            target = GpuCurve.Offsets(factory, target, c.Min / 1000 * 1000, c.Max / 1000 * 1000).Select((o, i) => factory[i] + o).ToArray();
            var now = g.CurveOn ? GpuCurve.Now(g.Curve) : GpuCurve.Shift(factory, c.Value);
            curveEdited = !target.SequenceEqual(now);
            if (Row("CoreBoost") is TuneRow r)
            {
                var hold = curveEdited || g.CurveOn;
                if (hold) r.Put(r.Now);
                if (r.IsEnabled == hold) { r.IsEnabled = !hold; r.Note = hold ? loc.Text("Tune.ByCurve") : ""; TuneClocks = tuneClocks.ToList(); }
            }
            ShowCurve(target);
            RaiseTune();
        }

        void ShowCurve(int[] target)
        {
            curveTarget = target;
            CurvePoints = target.Select((t, i) => new Point(selectedGpu.Curve[i].Uv / 1000.0, t / 1000.0)).ToList();
            // The low end only matters at rest: the drawing starts where the card reaches half its top clock.
            var f = CurveFactory; double top = f.Max(p => p.Y), left = Math.Floor(f.First(p => p.Y >= top / 2).X / 25) * 25, right = Math.Ceiling(f[f.Count - 1].X / 25) * 25;
            double high = Math.Ceiling(Math.Max(top * 1.2, CurvePoints.Max(p => p.Y) + 100) / 100) * 100, low = Math.Floor(Math.Min(top / 2, CurvePoints.First(p => p.X >= left).Y) / 100) * 100;
            if (curveRange.IsEmpty || high > curveRange.Bottom || low < curveRange.Top) CurveRange = new Rect(left, low, right - left, high - low);
            Raise(nameof(PointText));
        }

        // ---- applying ----
        class Test { public MacmGpu Gpu; public GpuSettings Back; public Dictionary<string, int> Locks; }
        Test testing;
        string tuneTest = "";
        /// <summary>How long new clocks wait for «Keep» before going back on their own.</summary>
        public Func<Task> TuneWindow { get; set; } = () => Task.Delay(20000);
        /// <summary>Ends when the last change was applied and, if it was on trial, kept or put back.</summary>
        public Task TuneEnd { get; private set; } = Task.CompletedTask;
        public string TuneTestText { get => tuneTest; private set { if (Set(ref tuneTest, value)) { Raise(nameof(IsTesting)); Raise(nameof(ShowTuneBar)); RaiseTune(); } } }
        public bool IsTesting => tuneTest.Length > 0;

        GpuSettings Pending()
        {
            var s = new GpuSettings();
            foreach (var r in TuneRows.Where(r => r.IsEdited && AfterburnerIds.Contains(r.Id))) s.Values[r.Id] = (int)r.Value * (IsClock(r.Id) ? 1000 : 1);
            if (curveEdited)
            {
                var o = GpuCurve.Offsets(GpuCurve.Factory(selectedGpu.Curve), curveTarget, int.MinValue, int.MaxValue);
                s.Curve = o.All(x => x == 0) ? new int[0] : o;
                if (s.Curve.Length == 0 && selectedGpu.CoreBoost.Value != 0 && !s.Values.ContainsKey("CoreBoost")) s.Values["CoreBoost"] = 0;
            }
            return s;
        }

        async Task ApplyTuneAsync()
        {
            var g = selectedGpu;
            if (g == null || !applyTune.CanExecute(null)) return;
            var s = Pending(); var locks = TuneRows.Where(r => r.IsEdited && GpuLocks.Keys.Contains(r.Id)).ToDictionary(r => r.Id, r => (int)r.Value);
            var raises = GpuStepper.Raises(g, s) || locks.TryGetValue(GpuLocks.CoreMin, out var min) && min > Row(GpuLocks.CoreMin).Now;
            if (raises && onBattery()) { Summary = loc.Text("Tune.Battery"); return; }
            var ask = new List<string>();
            if (raises)
            {
                if (pastAccepted.Count == 0) ask.Add(loc.Text("Tune.ConfirmFirst"));
                if (ctx.GpuStepper.PastLimit(g, s) && !pastAccepted.Contains(g.GpuId)) ask.Add(loc.Text("Tune.ConfirmPast"));
                if (scan.Startup == StartupApply.On) ask.Add(loc.Text("Tune.ConfirmStartup"));
            }
            if (ask.Count > 0 && (confirm == null || !confirm(string.Join("\n\n", ask)))) return;
            if (raises) pastAccepted.Add(g.GpuId);
            var back = GpuStepper.Back(g, s); var before = locks.Keys.ToDictionary(k => k, k => (int)Row(k).Now);
            var r0 = MacmApplyResult.Applied; string error = null;
            if (!await Op(() =>
            {
                if (!s.IsEmpty) r0 = ctx.GpuStepper.ApplyCustom(g, s);
                if (r0 == MacmApplyResult.Applied && locks.Count > 0) error = ctx.GpuLocks.Apply(g.GpuId, lockRange, locks);
            })) return;
            if (r0 != MacmApplyResult.Applied) { Summary = Describe(r0); await AnalyzeAsync(false); return; }
            Summary = error == null ? loc.Text("Tune.Applied") : string.Format(loc.Text("Tune.LockFailed"), error);
            Test mine = null;
            if (raises)
            {
                testing = mine = new Test { Gpu = g, Back = back, Locks = before };
                TuneTestText = loc.Text("Tune.Test");
            }
            RenderTuneAfter();
            await AnalyzeAsync(false);
            if (mine == null) return;
            await TuneWindow();
            if (testing == mine) await DropTuneAsync();
        }
        // The rows count as applied at once: a failed re-read must not leave them as still to do.
        void RenderTuneAfter() { foreach (var r in TuneRows) r.Now = r.Value; curveEdited = false; RaiseTune(); }

        async Task DropTuneAsync()
        {
            if (testing == null) return;
            var done = await Task.Run(() => PutBack());
            TuneTestText = "";
            Summary = done == MacmApplyResult.Applied ? loc.Text("Tune.WentBack") : string.Format(loc.Text("Overclock.RestoreFailed"), DescribeRevert(done));
            await AnalyzeAsync(false);
        }

        // Not through the runner: it skips work while busy, and this must always happen.
        MacmApplyResult PutBack()
        {
            var t = testing; testing = null;
            if (t == null) return MacmApplyResult.Applied;
            var r = MacmApplyResult.Applied;
            try
            {
                if (!t.Back.IsEmpty) for (var i = 0; i < 3; i++) if ((r = ctx.GpuStepper.ApplyCustom(t.Gpu, t.Back, true)) != MacmApplyResult.Busy) break;
                if (t.Locks.Count > 0) ctx.GpuLocks.Apply(t.Gpu.GpuId, lockRange, t.Locks);
            }
            catch (Exception e) { ctx.Log?.Invoke("error | gpu test not put back | " + e.Message); r = MacmApplyResult.NotAvailable; }
            return r;
        }

        void ReadLocks(MacmSnapshot snap)
        {
            var id = snap.Gpus.FirstOrDefault(x => x.GpuId == selectedGpu?.GpuId && HasControl(x))?.GpuId ?? snap.Gpus.FirstOrDefault(HasControl)?.GpuId;
            if (id == null || ctx.GpuLocks == null) { lockRange = null; lockRangeOf = null; return; }
            lockRange = ctx.GpuLocks.Range(id); lockRangeOf = id;
        }

        // ---- the fan ----
        double fanSpeed = 50;
        IReadOnlyList<Point> fanPoints; int selectedFan = -1;
        string fanMode = "auto";
        public ICommand FanAuto => fanAuto;
        public ICommand FanFixed => fanFixed;
        public ICommand FanCurve => fanCurve;
        public ICommand MoveFan { get; private set; }
        public bool HasFan => selectedGpu?.Fan?.Available == true && gpuState == GpuState.Ready;
        public string FanMode { get => fanMode; private set { fanMode = value; foreach (var n in new[] { nameof(FanMode), nameof(IsFanAuto), nameof(IsFanFixed), nameof(IsFanCurve), nameof(FanText) }) Raise(n); } }
        public bool IsFanAuto => fanMode == "auto";
        public bool IsFanFixed => fanMode == "fixed";
        public bool IsFanCurve => fanMode == "curve";
        public string FanText => loc.Text(fanMode == "auto" && ctx.GpuFan?.Failed == true ? "Fan.Failed" : "Fan." + fanMode + ".Info");
        public double FanMin => selectedGpu?.Fan?.Min ?? 0;
        public double FanMax => selectedGpu?.Fan?.Max ?? 100;
        public double FanSpeed { get => fanSpeed; set { if (Set(ref fanSpeed, Math.Round(value))) Raise(nameof(FanSpeedText)); } }
        public string FanSpeedText => fanSpeed.ToString("0", CultureInfo.CurrentCulture) + " %";
        public IReadOnlyList<Point> FanPoints { get => fanPoints; private set => Set(ref fanPoints, value); }
        public Rect FanRange { get; } = new Rect(20, 0, 80, 100);
        public int SelectedFan { get => selectedFan; set => Set(ref selectedFan, value); }

        void RenderFan(MacmGpu g)
        {
            Raise(nameof(HasFan)); Raise(nameof(FanMin)); Raise(nameof(FanMax));
            if (g == null || !g.Fan.Available) return;
            if (!g.FanAuto) FanSpeed = g.Fan.Value; else if (fanSpeed < FanMin) FanSpeed = Math.Max(50, FanMin);
            FanPoints = (ctx.GpuFan?.Points ?? GpuFanCurve.Factory).Select(p => new Point(p.Temp, p.Percent)).ToList();
            FanMode = ctx.GpuFan?.GpuId == g.GpuId ? "curve" : g.FanAuto ? "auto" : "fixed";
        }

        void MoveFanPoint(CurveMove m)
        {
            var p = ctx.GpuFan.Points.ToArray();
            // A point stays between its neighbours.
            var t = Math.Max(m.Index == 0 ? GpuFanCurve.MinTemp : p[m.Index - 1].Temp + 1, Math.Min(m.Index == p.Length - 1 ? GpuFanCurve.MaxTemp : p[m.Index + 1].Temp - 1, (int)Math.Round(m.X)));
            var y = (int)Math.Round(m.Y);
            for (var i = 0; i < p.Length; i++) p[i] = new FanPoint(i == m.Index ? t : p[i].Temp, i == m.Index ? y : i < m.Index ? Math.Min(p[i].Percent, y) : Math.Max(p[i].Percent, y));
            ctx.GpuFan.SetPoints(p);
            FanPoints = ctx.GpuFan.Points.Select(x => new Point(x.Temp, x.Percent)).ToList();
        }

        async Task SetFanAsync(string mode)
        {
            var g = selectedGpu;
            if (g == null || runner.IsBusy) return;
            var r = MacmApplyResult.Applied; var speed = (int)Math.Max(FanMin, Math.Min(FanMax, fanSpeed));
            if (mode == "fixed" && speed < 30 && (confirm == null || !confirm(loc.Text("Fan.ConfirmLow")))) return;
            if (!await Op(() =>
            {
                if (mode == "curve") { ctx.GpuFan.Start(g.GpuId); return; }
                ctx.GpuFan?.Stop();
                r = ctx.GpuStepper.ApplyCustom(g, new GpuSettings { Fan = mode == "auto" ? GpuSettings.AutoFan : speed });
            })) return;
            Summary = r == MacmApplyResult.Applied ? loc.Text("Tune.Applied") : Describe(r);
            await AnalyzeAsync(false);
        }

        // ---- settings with a name ----
        string presetName = "";
        IReadOnlyList<TunePresetRow> presets = new TunePresetRow[0];
        public string PresetName { get => presetName; set { if (Set(ref presetName, value ?? "")) savePreset?.RaiseCanExecuteChanged(); } }
        public IReadOnlyList<TunePresetRow> Presets { get => presets; private set => Set(ref presets, value); }

        void SavePreset_()
        {
            var g = selectedGpu; var p = new GpuPreset { GpuId = g.GpuId, Name = presetName.Trim() };
            foreach (var r in TuneRows.Where(r => AfterburnerIds.Contains(r.Id))) p.Values[r.Id] = (int)r.Value * (IsClock(r.Id) ? 1000 : 1);
            if (g.CurveOn || curveEdited)
            {
                var o = GpuCurve.Offsets(GpuCurve.Factory(g.Curve), curveTarget, int.MinValue, int.MaxValue);
                if (o.Any(x => x != 0)) { p.Curve = o.ToList(); p.Values.Remove("CoreBoost"); } else p.Values["CoreBoost"] = 0;
            }
            try { Summary = loc.Text(ctx.GpuPresets.Save(p) ? "Presets.Saved" : "Presets.Full"); PresetName = ""; }
            catch (Exception e) { Summary = string.Format(loc.Text("Tool.Failed"), e.Message); }
            RenderPresets(g);
        }

        void RenderPresets(MacmGpu g) => Presets = g == null || ctx.GpuPresets == null ? new TunePresetRow[0] : ctx.GpuPresets.For(g.GpuId).Select(p => new TunePresetRow
        {
            Name = p.Name,
            Values = string.Join(" · ", (p.Curve != null ? new[] { loc.Text("Presets.Curve") } : new string[0]).Concat(TuneRows.Where(r => p.Values.TryGetValue(r.Id, out var v) && v / (IsClock(r.Id) ? 1000 : 1) != r.Factory)
                .Select(r => r.Name + " " + ShowValue(r, p.Values[r.Id] / (IsClock(r.Id) ? 1000 : 1)))).DefaultIfEmpty(loc.Text("Overclock.Profile.Factory"))),
            Apply = new RelayCommand(_ => { var __ = ApplyPresetAsync(p); }, _ => testing == null && !runner.IsBusy),
            Delete = new RelayCommand(_ => { if (confirm?.Invoke(string.Format(loc.Text("Presets.ConfirmDelete"), p.Name)) != true) return; ctx.GpuPresets.Delete(p); RenderPresets(selectedGpu); }),
        }).ToList();

        // On the screen first, then the same way as anything moved by hand: same questions, same test.
        Task ApplyPresetAsync(GpuPreset p)
        {
            var g = selectedGpu;
            RenderTune(true);
            if (g.Curve.Count > 0 && (p.Curve == null || p.Curve.Count == g.Curve.Count))
            {
                var f = GpuCurve.Factory(g.Curve);
                if (p.Curve != null) SetCurve(f.Select((x, i) => x + p.Curve[i]).ToArray());
                else if (g.CurveOn) SetCurve(f);
            }
            foreach (var r in TuneRows) if (p.Values.TryGetValue(r.Id, out var v) && r.IsEnabled) r.Value = v / (IsClock(r.Id) ? 1000 : 1);
            if (!HasEdits) { Summary = loc.Text("Presets.Already"); return Task.CompletedTask; }
            return ApplyTuneAsync();
        }

        // ---- live ----
        IReadOnlyList<LiveLine> gpuLive = new LiveLine[0];
        public IReadOnlyList<LiveLine> GpuLive { get => gpuLive; private set { if (Set(ref gpuLive, value)) Raise(nameof(HasGpuLive)); } }
        public bool HasGpuLive => gpuLive.Count > 0;

        void RenderGpuLive(SensorSnapshot s)
        {
            var g = SensorsOf(s?.Gpus, selectedGpu?.GpuId, SelectedGpuOption?.Label);
            var l = new List<LiveLine>();
            void Add(string key, double? v, string unit) { if (v.HasValue) l.Add(new LiveLine { Name = loc.Text(key), Value = v.Value.ToString("0", CultureInfo.CurrentCulture) + " " + unit }); }
            double? mv = selectedGpu == null ? null : AfterburnerMonitoring.Gpu(s?.Afterburner, selectedGpu.Index, AfterburnerMonitoring.GpuVoltage), vram = selectedGpu == null ? null : AfterburnerMonitoring.Gpu(s?.Afterburner, selectedGpu.Index, AfterburnerMonitoring.MemoryTemperature);
            if (mv < 100) mv = null; // some cards read 0
            Add("GpuLive.Load", g?.LoadPercent, "%"); Add("GpuLive.Core", g?.CoreMhz, "MHz"); Add("GpuLive.Memory", g?.MemMhz, "MHz"); Add("GpuLive.Voltage", mv, "mV"); Add("GpuLive.Temp", g?.TempC, "°C");
            Add("GpuLive.Hotspot", g?.HotspotC, "°C"); Add("GpuLive.MemTemp", vram > 0 ? vram : null, "°C"); Add("GpuLive.Power", g?.PowerW, "W"); Add("GpuLive.Fan", g?.FanPercent, "%");
            if (g?.VramTotalBytes > 0) l.Add(new LiveLine { Name = "VRAM", Value = (g.VramUsedBytes.GetValueOrDefault() / 1073741824.0).ToString("0.0", CultureInfo.CurrentCulture) + " / " + (g.VramTotalBytes.Value / 1073741824.0).ToString("0.0", CultureInfo.CurrentCulture) + " GB" });
            if (g?.HeldBackBy != null) l.Add(new LiveLine { Name = loc.Text("GpuLive.Held"), Value = loc.Text("GpuLive.Held." + HeldBy(g.HeldBackBy.Value)) });
            GpuLive = l;
            CurveLive = g?.CoreMhz == null || selectedGpu == null ? (Point?)null : OnCurve(selectedGpu.Curve, g.CoreMhz.Value, mv);
        }

        /// <summary>Where the card is on its curve. Without a voltage reading (Afterburner only gives it when it is ticked there) it is the first point that reaches the clock, which is where a card stays.</summary>
        public static Point? OnCurve(IReadOnlyList<VfPoint> curve, double mhz, double? mv)
        {
            if (mv.HasValue) return new Point(mv.Value, mhz);
            for (var i = 0; i < curve.Count; i++) if (curve[i].Khz / 1000.0 >= mhz) return new Point(curve[i].Uv / 1000.0, mhz);
            return null;
        }

        /// <summary>The live readings of a card: by maker, and by name when there are several of the same one. Never another card's.</summary>
        public static GpuSensors SensorsOf(IReadOnlyList<GpuSensors> all, string gpuId, string label)
        {
            if (all == null || gpuId == null) return null;
            var nvidia = gpuId.StartsWith("VEN_10DE", StringComparison.Ordinal);
            var same = all.Where(x => x.Name != null && x.Name.StartsWith("NVIDIA", StringComparison.OrdinalIgnoreCase) == nvidia && (nvidia || gpuId.StartsWith("VEN_1002", StringComparison.Ordinal))).ToList();
            return same.Count == 1 ? same[0] : same.FirstOrDefault(x => label?.IndexOf(x.Name, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        /// <summary>The most serious of NVIDIA's reasons (nvml.h, nvmlClocksEventReason…).</summary>
        public static string HeldBy(ulong bits) => (bits & 0x60) != 0 ? "Heat" : (bits & 0x88) != 0 ? "Brake" : (bits & 0x4) != 0 ? "Power" : (bits & 0x2) != 0 ? "Lock" : (bits & 0x1) != 0 ? "Idle" : "None";
    }
}
