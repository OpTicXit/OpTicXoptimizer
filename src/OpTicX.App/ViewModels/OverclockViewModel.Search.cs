using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Analysis;
using OpTicX.Engine.Overclock;
using OpTicX.Engine.Overclock.Macm;

namespace OpTicX.App.ViewModels
{
    // «Buscar el límite»: the same steps as the page, judged by a test instead of by the user.
    public partial class OverclockViewModel
    {
        RelayCommand searchStart, searchStop;
        bool searching;
        volatile bool searchCancelled;
        string searchText;

        /// <summary>Replaced in tests.</summary>
        public Func<string, IGpuBench> OpenBench = id => new ComputeLoad(id);
        public Func<double?> GpuTemp;
        /// <summary>The last search, so tests can wait for it.</summary>
        public Task Search { get; private set; } = Task.FromResult(0);

        public ICommand SearchStart => searchStart ?? (searchStart = new RelayCommand(_ => Search = SearchAsync(), _ => CanSearch));
        public ICommand SearchStop => searchStop ?? (searchStop = new RelayCommand(_ => searchCancelled = true, _ => searching));
        bool CanSearch => gpuState == GpuState.Ready && selectedGpu != null && stepMode != StepMode.Testing && !runner.IsBusy;
        public bool IsSearching { get => searching; private set { if (Set(ref searching, value)) { Raise(nameof(IsNotSearching)); searchStop?.RaiseCanExecuteChanged(); } } }
        public bool IsNotSearching => !searching;
        public string SearchText { get => searchText ?? loc.Text("GpuSearch.Intro"); private set { searchText = value; Raise(nameof(SearchText)); } }

        async Task SearchAsync()
        {
            var g = selectedGpu;
            if (!CanSearch) return;
            if (onBattery()) { SearchText = loc.Text("Overclock.Step.Battery"); return; }
            if (scan.Startup == StartupApply.On) { SearchText = loc.Text("Overclock.Startup.On"); return; }
            // Nothing to try: say why before asking for anything.
            if (stepMode != StepMode.Next) { SearchText = stepMode == StepMode.Curve ? loc.Text("Overclock.Step.Curve") : stepMode == StepMode.AtLimit ? loc.Text("GpuSearch.AtLimit") + " " + LimitReason : loc.Text("Overclock.Step.None"); return; }
            if (confirm == null || !confirm(loc.Text("GpuSearch.Confirm"))) return;
            searchCancelled = false; IsSearching = true; SearchText = loc.Text("GpuSearch.Warm");
            GpuSearchResult r = null; Exception error = null; var startup = StartupApply.Unknown;
            await runner.RunAsync(() =>
            {
                try
                {
                    startup = ReadStartup(scan.Exe);
                    if (startup == StartupApply.On) return;
                    ctx.GpuStepper.RefreshLimits();
                    r = Run(g, startup);
                    ctx.Log?.Invoke("gpu search | " + r.Stop + " | kept " + r.Kept + " | steps " + r.Steps + " failed " + r.Failed + " | core " + r.CoreGain.ToString("0.0", CultureInfo.InvariantCulture) + " % memory " + r.MemoryGain.ToString("0.0", CultureInfo.InvariantCulture) + " %");
                }
                catch (Exception e) { error = e; ctx.Log?.Invoke("error | gpu search | " + e.Message); }
            });
            IsSearching = false;
            await AnalyzeAsync(false);
            SearchText = error != null ? string.Format(loc.Text("Tool.Failed"), error.Message)
                : r == null ? loc.Text("Overclock.Startup.On")
                : !r.Restored ? loc.Text("GpuSearch.NotRestored")
                : r.Stop != GpuSearchStop.None ? loc.Text("GpuSearch.Stop." + r.Stop)
                : r.Kept ? string.Format(loc.Text("GpuSearch.Better"), P(r.CoreGain), P(r.MemoryGain)) : string.Format(loc.Text("GpuSearch.Same"), r.Steps);
        }

        static string P(double v) => v.ToString("+0.0;-0.0;0.0", CultureInfo.CurrentCulture) + " %";

        GpuSearchResult Run(MacmGpu g, StartupApply startup)
        {
            OpTicX.Engine.SystemAccess.WindowsSensors own = null;
            var temp = GpuTemp;
            if (temp == null) { own = new OpTicX.Engine.SystemAccess.WindowsSensors(); temp = () => own.Read().Gpus.Max(x => x.TempC); }
            var bench = OpenBench(g.GpuId);
            var at = DateTime.MinValue; var why = GpuSearchStop.None;
            GpuSearchStop Check()
            {
                if (why != GpuSearchStop.None) return why; // once stopped it stays stopped, even if it cools down
                if (searchCancelled) return why = GpuSearchStop.Cancelled;
                if (DateTime.UtcNow - at < TimeSpan.FromSeconds(1)) return why;
                at = DateTime.UtcNow;
                return why = onBattery() ? GpuSearchStop.Unplugged : temp() >= ThermalRules.GpuStopC ? GpuSearchStop.TooHot : GpuSearchStop.None;
            }
            try
            {
                return new GpuSearch(ctx.GpuStepper, bench, () => { var s = ctx.Macm.Read(); return s.State == MacmState.Ready ? s.Gpus.FirstOrDefault(x => x.GpuId == g.GpuId) : null; }, Check)
                    .Run(scan.Hw.IsLaptop, startup, p => SearchText = p == null ? loc.Text("GpuSearch.Warm")
                        : string.Format(loc.Text("GpuSearch.Trying"), string.Join(", ", p.Values.Select(kv => loc.Text("Overclock.Control." + kv.Key) + " → " + GpuControlRowViewModel.Format(kv.Key, kv.Value)))));
            }
            finally { (bench as IDisposable)?.Dispose(); own?.Dispose(); }
        }
    }
}
