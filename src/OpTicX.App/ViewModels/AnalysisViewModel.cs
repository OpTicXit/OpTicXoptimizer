using System;
using System.Threading;
using System.Windows.Input;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Analysis;
using OpTicX.Engine.Engine;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.App.ViewModels
{
    /// <summary>«Analizar mi PC»: shown on Power and Overclock, one test at a time. Owns its own sampling, so leaving a page
    /// does not stop a play session; the short test does stop, because its graphics load is drawn on that page.</summary>
    public class AnalysisViewModel : ObservableObject
    {
        readonly CliContext ctx;
        readonly Localizer loc;
        readonly Func<string, bool> confirm;
        readonly Func<bool> onBattery;
        readonly Func<LiveReadings> liveFactory;
        readonly SynchronizationContext ui = SynchronizationContext.Current;
        readonly object gate = new object();
        readonly RelayCommand startShort, startPlay, stop;
        AnalysisRecorder recorder;
        LiveReadings live;
        CpuLoad cpuLoad;
        string message = "";

        public AnalysisViewModel(CliContext ctx, Localizer loc, Func<string, bool> confirm, Func<LiveReadings> liveFactory, Func<bool> onBattery = null)
        {
            this.ctx = ctx; this.loc = loc; this.confirm = confirm; this.liveFactory = liveFactory; this.onBattery = onBattery ?? PowerStatus.OnBattery;
            startShort = new RelayCommand(_ => Start(AnalysisMode.Short), _ => !IsRunning);
            startPlay = new RelayCommand(_ => Start(AnalysisMode.Play), _ => !IsRunning);
            stop = new RelayCommand(_ => StopNow(), _ => IsRunning);
            loc.LanguageChanged += (s, e) => RaiseAll();
        }

        public ICommand StartShort => startShort;
        public ICommand StartPlay => startPlay;
        public ICommand Stop => stop;
        /// <summary>A new result was saved and is already in use.</summary>
        public event Action Changed;

        public PcAnalysis Result => ctx.Analysis;
        public bool IsRunning => recorder != null;
        public bool IsIdle => !IsRunning;
        public bool IsGpuLoading => recorder?.Loading == true;
        public bool IsShort => recorder?.Mode == AnalysisMode.Short;
        public string Message { get => message; private set => Set(ref message, value); }

        bool IsLaptop => ctx.System?.IsLaptop == true;
        public string Title => IsRunning ? loc.Text("Analysis.Running")
            : Result == null ? loc.Text("Analysis.None")
            : string.Format(loc.Text("Analysis.Title"), loc.Text(IsLaptop ? "Power.Laptop" : "Power.Desktop").ToLowerInvariant(), loc.Text("Thermal." + Result.Cpu));
        public string Detail
        {
            get
            {
                var r = recorder;
                if (r != null)
                    return r.Mode == AnalysisMode.Play ? string.Format(loc.Text(r.EnoughData ? "Analysis.PlayReady" : "Analysis.PlayLeft"), Math.Ceiling(r.SecondsLeft / 60.0))
                        : string.Format(loc.Text(r.Loading ? "Analysis.Loading" : "Analysis.Idle"), r.SecondsLeft);
                var a = Result;
                if (a == null) return loc.Text("Analysis.NoneDetail");
                string T(ThermalState st, double? c) => st == ThermalState.NoData || !c.HasValue ? loc.Text("Analysis.NoReading") : string.Format(loc.Text("Analysis.AtLoad"), c.Value.ToString("0"));
                return "CPU: " + T(a.Cpu, a.CpuLoadC) + " · GPU: " + T(a.Gpu, a.GpuLoadC) + " · " + string.Format(loc.Text("Analysis.Done"), a.AtUtc.ToLocalTime().ToString("d"))
                    + (a.Cpu == ThermalState.NoData ? "\n" + loc.Text(IsLaptop ? "Analysis.CpuNoDataLaptop" : "Analysis.CpuNoDataDesktop") : "")
                    + (a.Gpu == ThermalState.NoData ? "\n" + loc.Text("Analysis.GpuNoData") : "");
            }
        }

        void Start(AnalysisMode mode)
        {
            if (IsRunning) return;
            if (onBattery()) { Message = loc.Text("Analysis.Battery"); return; }
            if (mode == AnalysisMode.Short && !confirm(loc.Text("Analysis.ShortConfirm"))) return;
            Message = "";
            var r = new AnalysisRecorder(mode);
            recorder = r;
            live = liveFactory();
            live.Sampled += (s, e) => OnSample(r, (LiveReadings)s);
            live.Start();
            RaiseAll();
        }

        void StopNow()
        {
            var r = recorder;
            if (r == null) return;
            lock (gate) { if (r.Mode == AnalysisMode.Play) r.Finish(); else r.Cancel(); }
            Finished(r);
        }

        // Runs on the sampling thread: the heat limits must work even if the window is slow to answer.
        void OnSample(AnalysisRecorder r, LiveReadings source)
        {
            lock (gate)
            {
                if (r != recorder || r.Stop != AnalysisStop.None) return;
                r.Add(source.Last, onBattery());
                if (r.Stop != AnalysisStop.None) { cpuLoad?.Dispose(); cpuLoad = null; }
                else if (r.Loading && cpuLoad == null) cpuLoad = new CpuLoad();
            }
            if (r.Stop != AnalysisStop.None) OnUi(() => Finished(r)); else OnUi(RaiseAll);
        }

        void Finished(AnalysisRecorder r)
        {
            if (r != recorder) return;
            lock (gate) { cpuLoad?.Dispose(); cpuLoad = null; recorder = null; }
            var l = live; live = null;
            ThreadPool.QueueUserWorkItem(_ => { try { l?.Dispose(); } catch { } }); // a slow sensor must not freeze the window
            string hw = null;
            try { hw = PcAnalysis.HardwareId(ctx.Hardware?.Read()); } catch (Exception e) { ctx.Log?.Invoke("error | analysis hardware | " + e.Message); }
            var a = r.Result(hw, DateTime.UtcNow);
            Message = loc.Text("Analysis.Stop." + r.Stop);
            if (a != null)
            {
                try { ctx.Analyses?.Save(a); } catch (Exception e) { ctx.Log?.Invoke("error | analysis save | " + e.Message); }
                ctx.UseAnalysis(a);
                ctx.Log?.Invoke("analysis | " + a.Mode + " | cpu " + a.Cpu + " " + a.CpuLoadC + " | gpu " + a.Gpu + " " + a.GpuLoadC + " | " + a.Stop);
            }
            RaiseAll();
            if (a != null) Changed?.Invoke();
        }

        /// <summary>The page was left or the window minimised: the short test cannot go on.</summary>
        public void OnHidden() { if (IsShort) StopNow(); }

        void OnUi(Action a) { if (ui != null) ui.Post(_ => a(), null); else a(); }

        void RaiseAll()
        {
            foreach (var n in new[] { nameof(Result), nameof(IsRunning), nameof(IsIdle), nameof(IsGpuLoading), nameof(IsShort), nameof(Title), nameof(Detail) }) Raise(n);
            startShort.RaiseCanExecuteChanged(); startPlay.RaiseCanExecuteChanged(); stop.RaiseCanExecuteChanged();
        }
    }
}
