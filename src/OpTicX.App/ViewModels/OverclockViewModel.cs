using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Input;
using OpTicX.App.Infrastructure;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Engine;
using OpTicX.Engine.Overclock;
using OpTicX.Engine.SystemAccess;
using OpTicX.Engine.Overclock.Macm;

namespace OpTicX.App.ViewModels
{
    public enum GpuState { NotInstalled, NotRunning, Incompatible, Ready }

    public class GpuOption { public string Label { get; set; } public MacmGpu Gpu { get; set; } }

    public class DisplayRow { public string Text { get; set; } public bool CanRaise { get; set; } public ICommand UseMax { get; set; } }

    public partial class OverclockViewModel : ObservableObject
    {
        const string AfterburnerUrl = "https://www.msi.com/Landing/afterburner/graphics-cards";
        static readonly string[] ControlIds = { "CoreBoost", "MemoryBoost", "CoreClock", "MemoryClock", "PowerLimit", "ThermalLimit" };
        enum StepMode { None, Curve, Testing, Next, Battery, AllStable, AtLimit }

        // Everything read from the PC; filled off the UI thread, shown on it (so no localized text is made while reading).
        class Scan
        {
            public HardwareInfo Hw; public CpuVerdict Verdict; public RamReport Ram; public List<MemoryCheck> Checks = new List<MemoryCheck>();
            public bool PlanOn, SysMain, CanUndo, UndoRisky;
            public List<KeyValuePair<string, MacmApplyResult>> Crashes = new List<KeyValuePair<string, MacmApplyResult>>();
            public List<string> Reset = new List<string>(); // GPUs whose test ended because a restart put Afterburner back at factory
            public List<DisplayInfo> Displays = new List<DisplayInfo>();
            public Dictionary<string, int[]> DriverCurves = new Dictionary<string, int[]>(); // what the driver adds to each point, for cards with a saved curve
            public string Exe; public MacmSnapshot Snap; public StartupApply Startup; public bool Battery; public MacmApplyResult? Interrupted;
        }

        readonly CliContext ctx;
        readonly OperationRunner runner;
        readonly Localizer loc;
        readonly Func<string, bool> confirm;
        readonly Func<bool> onBattery;
        readonly Action<string> openUrl, startProcess;
        readonly Action openPower;
        readonly Func<string> findAfterburner;
        readonly RelayCommand refresh, startAfterburner, applyMemory, undoMemory, stepUp, markStable, markFailed, restoreMine, restoreFactory;
        Scan scan;
        MacmGpu selectedGpu;
        IReadOnlyList<GpuOption> gpuOptions = new List<GpuOption>();
        StepMode stepMode;
        Dictionary<string, int> stepValues = new Dictionary<string, int>();
        bool hasProposal, hasOriginals, isAnalyzing;
        HashSet<string> crashStuck = new HashSet<string>(); // GPUs whose crash revert did not apply: only Failed / restore are allowed
        string summaryLine = "", loadError = "", cpuText = "", cpuGuide = "", turboText = "", ramText = "", ramGuide = "", stepText = "", startupWarning = "", summary = "";
        GpuState gpuState = GpuState.NotInstalled;
        IReadOnlyList<string> ramIssues = new string[0], memoryChecks = new string[0];
        IReadOnlyList<MacmGpu> gpus = new MacmGpu[0];

        public OverclockViewModel(CliContext ctx, OperationRunner runner, Localizer loc, Func<string, bool> confirm, Func<bool> onBattery,
            Action<string> openUrl, Action<string> startProcess, Action openPower = null, Func<string> findAfterburner = null, LiveReadings live = null, AnalysisViewModel analysis = null, Action openBios = null)
        {
            Analysis = analysis;
            if (analysis != null) analysis.Changed += () => { var __ = AnalyzeAsync(false); };
            passLimit = new RelayCommand(_ => PassLimit_(), _ => stepMode == StepMode.AtLimit && !runner.IsBusy);
            raiseRam = new RelayCommand(_ => RaiseRam_(openBios), _ => CanRaiseRam);
            Live = live; ui = SynchronizationContext.Current;
            if (live != null) live.Sampled += (s, e) => OnUi(ApplySample);
            this.ctx = ctx; this.runner = runner; this.loc = loc; this.confirm = confirm; this.onBattery = onBattery;
            this.openUrl = openUrl; this.startProcess = startProcess; this.openPower = openPower;
            this.findAfterburner = findAfterburner ?? (() => AfterburnerInstall.FindExe(ctx.Registry, File.Exists));
            refresh = new RelayCommand(_ => { var __ = AnalyzeAsync(true); }, _ => !runner.IsBusy);
            startAfterburner = new RelayCommand(_ => this.startProcess?.Invoke(scan.Exe), _ => scan?.Exe != null && gpuState != GpuState.Ready);
            applyMemory = new RelayCommand(_ => { var __ = MemoryAsync(true); }, _ => memoryChecks.Count > 0 && !runner.IsBusy);
            undoMemory = new RelayCommand(_ => { var __ = MemoryAsync(false); }, _ => scan != null && scan.CanUndo && !runner.IsBusy);
            stepUp = new RelayCommand(_ => { var __ = StepUpAsync(); },
                _ => gpuState == GpuState.Ready && selectedGpu != null && hasProposal && !scan.Battery && scan.Startup != StartupApply.On && !runner.IsBusy);
            markStable = new RelayCommand(_ => { var __ = CloseStepAsync(true); }, _ => gpuState == GpuState.Ready && stepMode == StepMode.Testing && !crashStuck.Contains(selectedGpu?.GpuId ?? "") && !runner.IsBusy);
            markFailed = new RelayCommand(_ => { var __ = CloseStepAsync(false); }, _ => gpuState == GpuState.Ready && stepMode == StepMode.Testing && !runner.IsBusy);
            restoreMine = new RelayCommand(_ => { var __ = RestoreAsync(true); }, _ => gpuState == GpuState.Ready && selectedGpu != null && HasControl(selectedGpu) && hasOriginals && !runner.IsBusy);
            restoreFactory = new RelayCommand(_ => { var __ = RestoreAsync(false); }, _ => gpuState == GpuState.Ready && selectedGpu != null && HasControl(selectedGpu) && !runner.IsBusy);
            Refresh = refresh; StartAfterburner = startAfterburner; ApplyMemoryFixes = applyMemory; UndoMemoryFixes = undoMemory;
            KeepDisplay = new RelayCommand(_ => KeepHz());
            StepUp = stepUp; MarkStable = markStable; MarkFailed = markFailed; RestoreMine = restoreMine; RestoreFactory = restoreFactory;
            emptyStandby = new RelayCommand(_ => { var __ = EmptyStandbyAsync(); }, _ => !runner.IsBusy);
            OpenAfterburnerPage = new RelayCommand(_ => this.openUrl?.Invoke(AfterburnerUrl));
            OpenPower = new RelayCommand(_ => this.openPower?.Invoke());
            InitTune();
            runner.PropertyChanged += (s, e) => RaiseCommands();
            loc.LanguageChanged += (s, e) => { searchText = null; Raise(nameof(SearchText)); if (scan != null) Render(); };
            if (!runner.IsBusy) { var started = AnalyzeAsync(true); }
            else
            {
                // Opened while another operation ran: read once, as soon as the runner is free.
                System.ComponentModel.PropertyChangedEventHandler whenIdle = null;
                whenIdle = (s, e) => { if (runner.IsBusy) return; runner.PropertyChanged -= whenIdle; var __ = AnalyzeAsync(true); };
                runner.PropertyChanged += whenIdle;
            }
        }

        readonly RelayCommand passLimit, raiseRam, emptyStandby;
        // Replaced by tests so they never touch this PC's memory.
        public Action StandbyCleaner { get; set; } = OpTicX.Engine.Tools.StandbyMemory.Empty;
        public ICommand EmptyStandby => emptyStandby;
        async Task EmptyStandbyAsync()
        {
            if (await Op(StandbyCleaner)) { Summary = loc.Text("Overclock.Standby.Done"); ctx.Log?.Invoke("clean | standby memory | ok"); }
        }
        public AnalysisViewModel Analysis { get; }
        public ICommand PassLimit => passLimit;
        public bool ShowPassLimit => stepMode == StepMode.AtLimit;
        public string LimitReason => selectedGpu == null || ctx.GpuStepper?.Thermal == null ? ""
            : loc.Text(ctx.GpuStepper.RecentErrors ? "Overclock.Limit.Errors" : "Overclock.Limit." + (ctx.Analysis?.Gpu ?? OpTicX.Engine.Analysis.ThermalState.NoData));

        // Past the limit only by hand, knowing it is a guess no longer.
        void PassLimit_()
        {
            var g = selectedGpu;
            if (g == null || confirm == null || !confirm(loc.Text("Overclock.Limit.Confirm"))) return;
            ctx.GpuStepper.GoPastLimit(g.GpuId);
            RenderGpu();
        }

        // RAM: OpTicX cannot write the BIOS. It remembers the speed, sends the user to the BIOS page and checks when they come back.
        public ICommand RaiseRam => raiseRam;
        public bool CanRaiseRam => scan != null && !scan.Hw.IsLaptop && scan.Ram.Issues.Any(i => i == RamIssue.BelowRated || i == RamIssue.BelowPartNumber);
        string ramCheck = "";
        public string RamCheckText { get => ramCheck; private set => Set(ref ramCheck, value); }

        void RaiseRam_(Action openBios)
        {
            try
            {
                if (ctx.RamTargetFile != null)
                {
                    (ctx.EnsureDataDir ?? (d => Directory.CreateDirectory(d)))(Path.GetDirectoryName(ctx.RamTargetFile));
                    SafeFile.WriteText(ctx.RamTargetFile, scan.Ram.ConfiguredMts.ToString(Inv));
                }
            }
            catch (Exception e) { ctx.Log?.Invoke("error | ram target | " + e.Message); }
            openBios?.Invoke();
        }

        // Only after a restart: before it the speed cannot have changed.
        static string RamResult(string file, int nowMts, DateTime bootUtc, Localizer loc)
        {
            try
            {
                if (file == null || nowMts <= 0 || !File.Exists(file) || File.GetLastWriteTimeUtc(file) > bootUtc || !int.TryParse(File.ReadAllText(file), out var before)) return "";
                if (nowMts <= before) return string.Format(loc.Text("Overclock.Ram.Same"), nowMts);
                return string.Format(loc.Text("Overclock.Ram.Raised"), before, nowMts);
            }
            catch (Exception) { return ""; }
        }
        static DateTime BootUtc() => DateTime.UtcNow - TimeSpan.FromMilliseconds(GetTickCount64());
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern ulong GetTickCount64();

        // ---- live panels (the one LiveReadings is owned by MainViewModel, which starts/stops it) ----
        const string Dash = "—";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        readonly SynchronizationContext ui;
        long totalRam;
        string cpuSpec = Dash, gpuSpec = Dash, ramSpec = Dash, liveCpu = Dash, liveGpu = Dash, liveRam = Dash;
        IReadOnlyList<double> cpuPoints = new double[0], gpuPoints = new double[0], ramPoints = new double[0];
        public LiveReadings Live { get; }
        public string CpuSpec { get => cpuSpec; private set => Set(ref cpuSpec, value); }
        public string GpuSpec { get => gpuSpec; private set => Set(ref gpuSpec, value); }
        public string RamSpec { get => ramSpec; private set => Set(ref ramSpec, value); }
        public string LiveCpuText { get => liveCpu; private set => Set(ref liveCpu, value); }
        public string LiveGpuText { get => liveGpu; private set => Set(ref liveGpu, value); }
        public string LiveRamText { get => liveRam; private set => Set(ref liveRam, value); }
        public IReadOnlyList<string> LiveTempLines { get => tempLines; private set { if (!tempLines.SequenceEqual(value)) Set(ref tempLines, value); } }
        public IReadOnlyList<string> LiveClockLines { get => clockLines; private set { if (!clockLines.SequenceEqual(value)) Set(ref clockLines, value); } }
        IReadOnlyList<string> tempLines = new string[0], clockLines = new string[0];
        public IReadOnlyList<double> LiveCpuPoints { get => cpuPoints; private set => Set(ref cpuPoints, value); }
        public IReadOnlyList<double> LiveGpuPoints { get => gpuPoints; private set => Set(ref gpuPoints, value); }
        public IReadOnlyList<double> LiveRamPoints { get => ramPoints; private set => Set(ref ramPoints, value); }

        public void OnShown() => Live?.Start();
        public void OnHidden() => Live?.Stop();

        void OnUi(Action a) { if (ui != null) ui.Post(_ => a(), null); else a(); }
        static double Clamp(double v) => Math.Max(0, Math.Min(1, v));

        void ApplySample()
        {
            var h = Live.Recent(60);
            LiveCpuPoints = h.Where(x => x.Cpu.HasValue).Select(x => Clamp(x.Cpu.Value / 100)).ToList();
            LiveGpuPoints = h.Where(x => x.Gpu.HasValue).Select(x => Clamp(x.Gpu.Value / 100)).ToList();
            LiveRamPoints = totalRam > 0 ? h.Where(x => x.AvailableRam.HasValue).Select(x => Clamp(1 - (double)x.AvailableRam.Value / totalRam)).ToList() : new List<double>();
            var l = Live.Last;
            LiveCpuText = l?.Cpu == null ? Dash : l.Cpu.Value.ToString("0", Inv) + " %";
            LiveGpuText = l?.Gpu == null ? Dash : l.Gpu.Value.ToString("0", Inv) + " %";
            LiveRamText = l?.AvailableRam == null ? Dash : (l.AvailableRam.Value / 1073741824.0).ToString("0.0", Inv) + " GB";
            LiveTempLines = SensorLines.Temps(l?.Sensors, loc.Text);
            LiveClockLines = SensorLines.Clocks(l?.Sensors, loc.Text);
            RenderGpuLive(l?.Sensors);
        }

        void RenderSpecs(HardwareInfo hw, double gb)
        {
            totalRam = hw.TotalRamBytes;
            var c = hw.Cpu;
            CpuSpec = string.IsNullOrWhiteSpace(c?.Name) ? Dash : c.Name.Trim() + (c.Cores > 0 ? " (" + c.Cores + "/" + c.Threads + ")" : "");
            var g = hw.Gpus.Where(x => !string.IsNullOrEmpty(x.Name)).Select(x => x.Name).ToList();
            GpuSpec = g.Count == 0 ? Dash : string.Join(", ", g);
            var speed = hw.Ram.Select(m => m.ConfiguredMts > 0 ? m.ConfiguredMts : m.SpeedMts).FirstOrDefault(x => x > 0);
            RamSpec = hw.TotalRamBytes <= 0 ? Dash : gb + " GB" + (hw.Ram.Count > 0 ? " · " + hw.Ram.Count + " × " + (hw.Ram[0].FormFactor == 12 ? "SO-DIMM" : "DIMM") : "") + (speed > 0 ? " · " + speed + " MT/s" : "");
            if (Live != null) ApplySample();
        }

        public ICommand Refresh { get; }
        public ICommand OpenAfterburnerPage { get; }
        public ICommand StartAfterburner { get; }
        public ICommand ApplyMemoryFixes { get; }
        public ICommand UndoMemoryFixes { get; }
        public ICommand StepUp { get; }
        public ICommand MarkStable { get; }
        public ICommand MarkFailed { get; }
        public ICommand RestoreMine { get; }
        public ICommand RestoreFactory { get; }
        public ICommand OpenPower { get; }

        public ObservableCollection<GpuControlRowViewModel> GpuRows { get; } = new ObservableCollection<GpuControlRowViewModel>();
        public IReadOnlyList<MacmGpu> Gpus { get => gpus; private set => Set(ref gpus, value); }
        public MacmGpu SelectedGpu { get => selectedGpu; set { if (Set(ref selectedGpu, value)) { Raise(nameof(SelectedGpuOption)); Raise(nameof(GpuTitle)); RenderGpu(); } } }
        // What the picker binds to: WPF cannot bind the fields of MacmGpu, and a gamer wants the card name.
        public IReadOnlyList<GpuOption> GpuOptions { get => gpuOptions; private set => Set(ref gpuOptions, value); }
        public GpuOption SelectedGpuOption { get => gpuOptions.FirstOrDefault(o => o.Gpu == selectedGpu); set => SelectedGpu = value?.Gpu; }
        public string GpuTitle => SelectedGpuOption?.Label ?? loc.Text("Overclock.Section.Gpu");

        public bool IsAnalyzing { get => isAnalyzing; private set => Set(ref isAnalyzing, value); }
        public string AnalyzingText => loc.Text("Overclock.Analyzing");
        public string LoadError { get => loadError; private set => Set(ref loadError, value); }
        public string SummaryLine { get => summaryLine; private set => Set(ref summaryLine, value); }
        public string CpuText { get => cpuText; private set => Set(ref cpuText, value); }
        public string CpuGuide { get => cpuGuide; private set => Set(ref cpuGuide, value); }
        public string TurboText { get => turboText; private set => Set(ref turboText, value); }
        public string RamText { get => ramText; private set => Set(ref ramText, value); }
        public IReadOnlyList<string> RamIssues { get => ramIssues; private set => Set(ref ramIssues, value); }
        public string RamGuide { get => ramGuide; private set => Set(ref ramGuide, value); }
        public IReadOnlyList<string> MemoryChecks { get => memoryChecks; private set => Set(ref memoryChecks, value); }
        public GpuState GpuState { get => gpuState; private set => Set(ref gpuState, value); }
        public string GpuStateText => loc.Text("Overclock.GpuState." + gpuState);
        public string StepText { get => stepText; private set => Set(ref stepText, value); }
        public string StartupWarning { get => startupWarning; private set => Set(ref startupWarning, value); }
        public string Summary { get => summary; private set => Set(ref summary, value); }

        void RaiseCommands()
        {
            foreach (var c in new[] { refresh, startAfterburner, applyMemory, undoMemory, stepUp, markStable, markFailed, restoreMine, restoreFactory, emptyStandby }) c.RaiseCanExecuteChanged();
            searchStart?.RaiseCanExecuteChanged(); RaiseTune();
        }

        // ---- reading (through the runner) ----

        // A failure keeps what was shown and goes to LoadError, never over a result in Summary.
        async Task AnalyzeAsync(bool full)
        {
            if (runner.IsBusy) return;
            var fresh = full || scan == null;
            var s = fresh ? new Scan() : scan;
            IsAnalyzing = true;
            try
            {
                var ran = false;
                await runner.RunAsync(() => { Gather(s, fresh); ran = true; });
                if (!ran) throw new InvalidOperationException("overclock read did not run");
                scan = s;
                Render();
                LoadError = "";
            }
            catch (Exception e) { LoadError = e.Message; }
            finally { IsAnalyzing = false; RaiseCommands(); }
        }

        void Gather(Scan s, bool hardware)
        {
            s.Displays = Try(() => ctx.Displays?.List()?.ToList(), null) ?? new List<DisplayInfo>();
            if (hardware)
            {
                s.Hw = ctx.Hardware.Read();
                s.Verdict = CpuAnalysis.Analyze(s.Hw.Cpu, s.Hw.IsLaptop, ctx.OverclockContent);
                s.Ram = RamAnalysis.Analyze(s.Hw, ctx.OverclockContent);
                GatherMemory(s);
                s.PlanOn = Try(() => { var active = PowerSchemeChange.ActiveGuid(ctx.Commands); return active == PowerSchemeChange.OpticxGuid || active == PowerSchemeChange.Own("ultra").Guid; }, false);
                var sysmain = ctx.Catalog?.Tweaks.FirstOrDefault(t => t.Id == "sysmain-off");
                s.SysMain = sysmain != null && IsLowRam(s.Hw) && Try(() => ctx.Engine.Detect(sysmain) == TweakState.Applied, false);
            }
            s.Exe = Try(findAfterburner, null);
            s.Battery = onBattery();
            s.Interrupted = null;
            s.Crashes = new List<KeyValuePair<string, MacmApplyResult>>();
            s.Reset = new List<string>();
            s.Startup = StartupApply.Unknown;
            s.DriverCurves = new Dictionary<string, int[]>();
            // Read never throws: an access error comes back as Incompatible, so CPU and RAM still show.
            s.Snap = ctx.Macm?.Read() ?? new MacmSnapshot { State = MacmState.NotRunning };
            if (s.Snap.State != MacmState.Ready || ctx.GpuStepper == null) return;

            ctx.GpuStepper.RefreshLimits();
            s.Crashes = ctx.GpuStepper.CheckCrashes(s.Snap.Gpus);
            // A crashed GPU keeps its crash handling and message; the others are checked for a restart and for the battery.
            var others = s.Snap.Gpus.Where(g => !s.Crashes.Any(c => c.Key == g.GpuId)).ToList();
            s.Reset = ctx.GpuStepper.CheckReset(others);
            if (s.Battery)
                foreach (var g in others.Where(g => ctx.GpuStepper.State(g.GpuId).Steps.Any(x => x.Status == StepStatus.Testing)))
                    s.Interrupted = ctx.GpuStepper.MarkInterrupted(g);
            // After every change too: Afterburner does not do it on its own and the old MHz would be drawn as the new ones.
            var reread = ctx.Macm.RefreshCurve(TimeSpan.FromSeconds(2));
            s.Snap = ctx.Macm.Read(); // crash handling and reverts may have changed the values
            s.Startup = ReadStartup(s.Exe);
            ReadLocks(s.Snap);
            s.DriverCurves = ctx.DriverCurve == null || ctx.GpuPresets == null ? new Dictionary<string, int[]>()
                : s.Snap.Gpus.Where(g => ctx.GpuPresets.For(g.GpuId).Any(p => p.Curve != null)).GroupBy(g => g.GpuId).ToDictionary(g => g.Key, g => Try(() => ctx.DriverCurve.Offsets(g.Key), null));
            ctx.GpuStepper.SettleCurves(s.Snap, reread, id => id == lockRangeOf ? lockRange?.CoreMax * 1000 : null);
        }

        static StartupApply ReadStartup(string exe) =>
            exe == null ? StartupApply.Unknown : AfterburnerStartup.Read(Path.GetDirectoryName(exe), d => Directory.GetFiles(d), File.ReadAllText);

        void GatherMemory(Scan s)
        {
            var paging = new PagingFilesChange(ctx.Registry);
            var comp = new MemoryCompressionChange(ctx.Commands);
            // Unreadable state is never reported as a problem.
            s.Checks = OpTicX.Engine.Overclock.MemoryChecks.Find(s.Hw.TotalRamBytes, Try(paging.ReadCurrent, paging.DefaultValue), Try(comp.ReadCurrent, null));
            s.CanUndo = new IChange[] { paging, comp }.Any(c => ctx.Engine.SavedKeys(c.Scope, c.Key).Contains(c.Key));
            // Undo puts back what was there before: warn when that was the page file off or compression off.
            s.UndoRisky = (ctx.Engine.TryGetSaved(paging, out var savedPaging) && string.IsNullOrWhiteSpace(savedPaging))
                || (ctx.Engine.TryGetSaved(comp, out var savedComp) && savedComp == "False");
        }

        static T Try<T>(Func<T> f, T fallback) { try { return f(); } catch (Exception) { return fallback; } }

        static bool HasControl(MacmGpu g) => g.Controls.Any(c => c != null && c.Available);

        static bool IsLowRam(HardwareInfo hw) => hw.TotalRamBytes > 0 && Math.Round(hw.TotalRamBytes / 1073741824.0) <= 8;

        // ---- showing (UI thread) ----

        void Render()
        {
            var s = scan; var hw = s.Hw;
            var gb = Math.Round(hw.TotalRamBytes / 1073741824.0);
            var cpu = hw.Cpu?.Name?.Trim() ?? "?";
            var parts = new List<string>
            {
                loc.Text(hw.IsLaptop ? "Overclock.Laptop" : "Overclock.Desktop"),
                cpu + (hw.Cpu != null && hw.Cpu.Cores > 0 ? " (" + string.Format(loc.Text("Overclock.Cores"), hw.Cpu.Cores) + ")" : ""),
                gb + " GB" + (s.Ram.TypeName != null ? " " + s.Ram.TypeName : ""),
            };
            if (hw.Gpus.Count > 0) parts.Add(string.Join(", ", hw.Gpus.Select(g => g.Name)));
            SummaryLine = string.Format(loc.Text("Overclock.YourPc"), string.Join(" · ", parts));

            RenderSpecs(hw, gb);
            RenderDisplays(s.Displays);
            CpuText = cpu + " · " + loc.Text("Overclock.Cpu." + s.Verdict);
            TurboText = loc.Text(s.PlanOn ? "Overclock.Turbo.On" : "Overclock.Turbo.Off");
            var brand = Brand(hw.Board);
            var platform = CpuAnalysis.Platform(hw.Cpu);
            var ram = platform == "intel" ? "ram-xmp-" : "ram-expo-";
            CpuGuide = s.Verdict == CpuVerdict.Locked ? Guide("cpu-locked", null)
                : s.Verdict == CpuVerdict.Unlocked && platform != null ? Guide("cpu-" + platform + "-" + brand, "cpu-" + platform + "-generic") : "";
            RamGuide = hw.IsLaptop ? Guide("ram-laptop", null) : platform == null ? "" : Guide(ram + brand, ram + "generic");

            RamText = RamLine(hw, s.Ram, gb);
            RamCheckText = RamResult(ctx.RamTargetFile, s.Ram.ConfiguredMts, BootUtc(), loc);
            Raise(nameof(CanRaiseRam)); raiseRam.RaiseCanExecuteChanged();
            var issues = s.Ram.Issues.Select(i => string.Format(loc.Text("Overclock.RamIssue." + i), s.Ram.PartNumberMts, s.Ram.ConfiguredMts)).ToList();
            if (s.SysMain) issues.Add(loc.Text("Overclock.SysMainLowRam"));
            RamIssues = issues;
            MemoryChecks = s.Checks.Select(c => loc.Text("Overclock.Mem." + c)).ToList();

            GpuState = ctx.GpuStepper == null || ctx.Macm == null ? GpuState.NotInstalled
                : s.Snap.State == MacmState.Ready ? GpuState.Ready
                : s.Snap.State == MacmState.Incompatible ? GpuState.Incompatible
                : s.Exe == null ? GpuState.NotInstalled : GpuState.NotRunning;
            Raise(nameof(GpuStateText)); Raise(nameof(AnalyzingText));
            StartupWarning = GpuState != GpuState.Ready || s.Startup == StartupApply.Off ? "" : loc.Text("Overclock.Startup." + s.Startup);
            // Every event of this read is shown; none hides another.
            var events = s.Crashes.Select(c => CrashText(c.Value)).ToList();
            if (s.Reset.Count > 0) events.Add(loc.Text("Overclock.StepResetByRestart"));
            if (s.Interrupted.HasValue)
                events.Add(s.Interrupted == MacmApplyResult.Applied ? loc.Text("Overclock.StepInterrupted") : string.Format(loc.Text("Overclock.RevertNotApplied"), DescribeRevert(s.Interrupted.Value)));
            if (events.Count > 0) Summary = string.Join("\r\n", events);

            var list = GpuState == GpuState.Ready ? s.Snap.Gpus : new List<MacmGpu>();
            var previous = selectedGpu?.GpuId; // read before Gpus changes: a bound list may clear the selection
            Gpus = list;
            GpuOptions = Labels(list, s.Hw.Gpus);
            // Same GPU keeps the selection but takes the fresh read.
            selectedGpu = list.FirstOrDefault(g => g.GpuId == previous) ?? list.FirstOrDefault(HasControl) ?? list.FirstOrDefault();
            crashStuck = new HashSet<string>(s.Crashes.Where(c => c.Value != MacmApplyResult.Applied).Select(c => c.Key));
            Raise(nameof(SelectedGpu)); Raise(nameof(SelectedGpuOption)); Raise(nameof(GpuTitle));
            RenderGpu();
        }

        // Friendly names come from the hardware scan, matched by PCI vendor id; several cards of one vendor are taken in order.
        static List<GpuOption> Labels(IReadOnlyList<MacmGpu> list, IList<GpuInfo> hw)
        {
            var used = new Dictionary<string, int>();
            var result = new List<GpuOption>();
            foreach (var g in list)
            {
                var m = Regex.Match(g.GpuId ?? "", @"VEN_([0-9A-Fa-f]{4})", RegexOptions.CultureInvariant);
                var id = m.Success ? m.Groups[1].Value.ToUpperInvariant() : "";
                var vendor = id == "10DE" ? "nvidia" : id == "1002" ? "amd" : id == "8086" ? "intel" : null;
                var brand = vendor == "nvidia" ? "NVIDIA" : vendor == "amd" ? "AMD" : vendor == "intel" ? "Intel" : null;
                var label = "GPU " + g.Index;
                if (vendor != null)
                {
                    used.TryGetValue(vendor, out var n);
                    used[vendor] = n + 1;
                    var named = hw?.Where(x => x.Vendor == vendor && !string.IsNullOrWhiteSpace(x.Name)).Skip(n).FirstOrDefault();
                    label = named != null ? named.Name : label + " · " + brand;
                }
                result.Add(new GpuOption { Label = label, Gpu = g });
            }
            return result;
        }

        void RenderGpu()
        {
            GpuRows.Clear();
            var g = selectedGpu;
            if (g != null)
            {
                // One row per clock: the plain clock only when the GPU offers it without the boost (offset) control, else the boost row.
                var plainCore = g.CoreClock.Available && !g.CoreBoost.Available;
                var plainMemory = g.MemoryClock.Available && !g.MemoryBoost.Available;
                foreach (var id in ControlIds)
                {
                    if ((id == "CoreBoost" && plainCore) || (id == "CoreClock" && !plainCore) || (id == "MemoryBoost" && plainMemory) || (id == "MemoryClock" && !plainMemory)) continue;
                    GpuRows.Add(new GpuControlRowViewModel(id, g.Control(id), loc, g.Control(id)?.Available == true ? ctx.GpuStepper?.Limit(g, id) : null));
                }
                // Reads the state file: only when no operation is running (the language handler skips the GPU part while busy).
                if (!runner.IsBusy)
                    try { EvaluateStep(g); }
                    catch (Exception e) { LoadError = e.Message; }
            }
            else { stepMode = StepMode.None; hasProposal = false; hasOriginals = false; stepValues = new Dictionary<string, int>(); }
            StepText = StepLine();
            RenderProfiles(); RenderTune();
            Raise(nameof(ShowPassLimit)); Raise(nameof(LimitReason));
            RaiseCommands(); passLimit.RaiseCanExecuteChanged();
        }

        void EvaluateStep(MacmGpu g)
        {
            var st = ctx.GpuStepper.State(g.GpuId);
            var testing = st.Steps.LastOrDefault(x => x.Status == StepStatus.Testing);
            var next = ctx.GpuStepper.Next(g, scan.Hw.IsLaptop, scan.Battery);
            hasProposal = next != null;
            hasOriginals = st.Originals.Count > 0;
            stepValues = testing != null ? testing.Values : next?.Values ?? new Dictionary<string, int>();
            stepMode = testing != null ? StepMode.Testing : next != null ? StepMode.Next
                : g.CurveOn ? StepMode.Curve
                : scan.Battery ? StepMode.Battery
                : ctx.GpuStepper.StoppedByLimit(g, scan.Hw.IsLaptop, scan.Battery) ? StepMode.AtLimit
                : st.Steps.Any(x => x.Status == StepStatus.Stable) ? StepMode.AllStable : StepMode.None;
        }

        string StepLine()
        {
            var values = string.Join(", ", ControlIds.Where(stepValues.ContainsKey).Select(k => loc.Text("Overclock.Control." + k) + " → " + GpuControlRowViewModel.Format(k, stepValues[k])));
            switch (stepMode)
            {
                case StepMode.Testing: return string.Format(loc.Text("Overclock.Step.Testing"), values);
                case StepMode.Next: return string.Format(loc.Text("Overclock.Step.Next"), values);
                case StepMode.Curve: return loc.Text("Overclock.Step.Curve");
                case StepMode.Battery: return loc.Text("Overclock.Step.Battery");
                case StepMode.AtLimit: return loc.Text("Overclock.Step.AtLimit");
                case StepMode.AllStable: return loc.Text("Overclock.Step.AllStable");
                default: return selectedGpu == null ? "" : loc.Text("Overclock.Step.None");
            }
        }

        string RamLine(HardwareInfo hw, RamReport rep, double gb)
        {
            if (hw.Ram.Count == 0) return gb + " GB";
            var form = hw.Ram[0].FormFactor == 12 ? "SO-DIMM" : "DIMM";
            var type = (rep.TypeName ?? "") + (rep.ConfiguredMts > 0 ? (rep.TypeName != null ? "-" : "") + rep.ConfiguredMts : "");
            var modules = string.Format(loc.Text(hw.Ram.Count == 1 ? "Overclock.Ram.Module" : "Overclock.Ram.Modules"), hw.Ram.Count, form);
            var slow = rep.Issues.Contains(RamIssue.BelowRated) || rep.Issues.Contains(RamIssue.BelowPartNumber);
            return gb + " GB " + type + " (" + modules + ") · " + loc.Text(slow ? "Overclock.Ram.Slow" : "Overclock.Ram.AtRated");
        }

        static string Brand(BoardInfo b)
        {
            var m = ((b?.Manufacturer ?? "") + " " + (b?.Product ?? "")).ToLowerInvariant();
            return m.Contains("asus") ? "asus" : m.Contains("msi") || m.Contains("micro-star") ? "msi" : m.Contains("gigabyte") ? "gigabyte" : m.Contains("asrock") ? "asrock" : "generic";
        }

        // The brand's guide, else the generic one; empty when the content has neither.
        string Guide(string key, string fallback)
        {
            var guides = ctx.OverclockContent.Guides;
            if (guides.TryGetValue(key, out var g) && g != null) return loc.Pick(g);
            return fallback != null && guides.TryGetValue(fallback, out g) && g != null ? loc.Pick(g) : "";
        }

        string Describe(MacmApplyResult r) => loc.Text("Overclock.Result." + r);

        // A revert or restore with nothing to write back: never the step-only text (battery, «apply at startup», no more steps).
        string DescribeRevert(MacmApplyResult r) => r == MacmApplyResult.NotAvailable ? loc.Text("Overclock.Result.NothingToRestore") : Describe(r);

        string CrashText(MacmApplyResult r) => r == MacmApplyResult.Applied ? loc.Text("Overclock.CrashReverted")
            : string.Format(loc.Text("Overclock.CrashNotReverted"), DescribeRevert(r));

        // ---- displays: refresh rate ----

        public ObservableCollection<DisplayRow> DisplayRows { get; } = new ObservableCollection<DisplayRow>();
        public bool HasNoDisplays => DisplayRows.Count == 0;
        public string DisplayKeepText { get => displayKeep; private set { if (Set(ref displayKeep, value)) Raise(nameof(ShowDisplayKeep)); } }
        public bool ShowDisplayKeep => !string.IsNullOrEmpty(displayKeep);
        public ICommand KeepDisplay { get; }
        // How long a new refresh rate waits for «Mantener» before going back on its own (a black screen can't be clicked).
        public Func<Task> KeepWindow { get; set; } = () => Task.Delay(15000);
        string displayKeep;
        object pendingRevert;
        string pendingDevice; int pendingHz, pendingFrom;

        // «Mantener»: only now is the new rate saved, so a black screen plus a power-off still boots at the old one.
        void KeepHz()
        {
            if (pendingRevert == null) return;
            pendingRevert = null; DisplayKeepText = null;
            string err;
            try { err = ctx.Displays.SetHz(pendingDevice, pendingHz, true); } catch (Exception e) { err = e.Message; }
            ctx.Log?.Invoke("display | " + pendingDevice + " | keep " + pendingHz + " Hz | " + (err ?? "ok"));
            Summary = err == null ? loc.Text("Overclock.Display.Kept") : string.Format(loc.Text("Overclock.Display.Failed"), err);
        }

        /// <summary>The app is closing while a new rate waits for «Mantener»: nobody would put the old one back afterwards.</summary>
        public void EndDisplayTest()
        {
            PutBack();
            if (pendingRevert == null) return;
            pendingRevert = null;
            string err;
            try { err = ctx.Displays.SetHz(pendingDevice, pendingFrom, false); } catch (Exception e) { err = e.Message; }
            ctx.Log?.Invoke("display | " + pendingDevice + " | revert " + pendingFrom + " Hz | " + (err ?? "ok"));
        }

        void RenderDisplays(IEnumerable<DisplayInfo> displays)
        {
            DisplayRows.Clear();
            foreach (var d in displays)
            {
                var d0 = d;
                var atMax = d.Hz >= d.MaxHz;
                DisplayRows.Add(new DisplayRow
                {
                    Text = (string.IsNullOrWhiteSpace(d.Name) ? d.Device : d.Name.Trim()) + ": " + d.Width + "×" + d.Height + " · " + d.Hz + " Hz · "
                        + string.Format(loc.Text("Overclock.Display.Max"), d.MaxHz) + (atMax ? " · " + loc.Text("Overclock.Display.AtMax") : ""),
                    CanRaise = !atMax,
                    UseMax = new RelayCommand(_ => { var __ = UseMaxHzAsync(d0); }, _ => !atMax && pendingRevert == null && !runner.IsBusy),
                });
            }
            Raise(nameof(HasNoDisplays));
        }

        async Task UseMaxHzAsync(DisplayInfo d)
        {
            if (pendingRevert != null || ctx.Displays == null) return;
            string err = null, device = d.Device;
            int from = d.Hz, to = d.MaxHz; // copied: the row's object may be re-read meanwhile
            if (!await Op(() => err = ctx.Displays.SetHz(device, to, false))) return;
            ctx.Log?.Invoke("display | " + device + " | " + from + " -> " + to + " Hz | " + (err ?? "ok"));
            if (err != null) { Summary = string.Format(loc.Text("Overclock.Display.Failed"), err); return; }
            var token = new object();
            pendingRevert = token; pendingDevice = device; pendingHz = to; pendingFrom = from;
            DisplayKeepText = string.Format(loc.Text("Overclock.Display.KeepAsk"), to, from);
            foreach (var r in DisplayRows) (r.UseMax as RelayCommand)?.RaiseCanExecuteChanged();
            await KeepWindow();
            if (pendingRevert == token)
            {
                pendingRevert = null;
                // Not through the runner: it skips work while busy, and this revert must always happen.
                try { err = ctx.Displays.SetHz(device, from, false); } catch (Exception e) { err = e.Message; }
                ctx.Log?.Invoke("display | " + device + " | revert " + from + " Hz | " + (err ?? "ok"));
                Summary = err == null ? string.Format(loc.Text("Overclock.Display.Reverted"), from) : string.Format(loc.Text("Overclock.Display.Failed"), err);
            }
            DisplayKeepText = null;
            await AnalyzeAsync(false);
        }

        // ---- actions ----

        async Task<bool> Op(Action work)
        {
            try { await runner.RunAsync(work); return true; }
            catch (Exception e) { Summary = e.Message; return false; }
        }

        // The first change of a GPU asks first; no confirm callback or a "no" touches nothing.
        async Task StepUpAsync()
        {
            var g = selectedGpu;
            if (g == null || !stepUp.CanExecute(null)) return;
            if (ctx.GpuStepper.State(g.GpuId).Steps.Count == 0 && (confirm == null || !confirm(loc.Text("Overclock.ConfirmFirst")))) return;
            var r = MacmApplyResult.NotAvailable;
            var startup = StartupApply.Unknown;
            // The option may have been turned on since the last read: look again right before writing.
            if (await Op(() => { startup = ReadStartup(scan.Exe); if (startup != StartupApply.On) { ctx.GpuStepper.RefreshLimits(); r = ctx.GpuStepper.ApplyNext(g, scan.Hw.IsLaptop, onBattery(), startup); } }))
                Summary = startup == StartupApply.On ? loc.Text("Overclock.Startup.On") : Describe(r);
            await AnalyzeAsync(false);
        }

        async Task CloseStepAsync(bool stable)
        {
            var g = selectedGpu;
            if (g == null || !(stable ? markStable : markFailed).CanExecute(null)) return;
            var r = MacmApplyResult.Applied;
            var crashed = false;
            // A test that ended unplugged (any PC) is interrupted, not stable (spec 5.2).
            var interrupted = stable && onBattery();
            if (!await Op(() =>
            {
                // A crash since the step was applied makes it failed (reverted), whatever the button said.
                var crash = stable ? ctx.GpuStepper.CheckCrashes(new[] { g }) : new List<KeyValuePair<string, MacmApplyResult>>();
                crashed = crash.Count > 0;
                if (crashed) r = crash[0].Value;
                else if (interrupted) r = ctx.GpuStepper.MarkInterrupted(g);
                else if (stable) ctx.GpuStepper.MarkStable(g.GpuId);
                else r = ctx.GpuStepper.MarkFailed(g);
            })) return;
            // A revert that did not apply leaves the step in test: say so, never claim success.
            Summary = crashed ? CrashText(r)
                : r != MacmApplyResult.Applied ? string.Format(loc.Text("Overclock.RevertNotApplied"), DescribeRevert(r))
                : loc.Text(interrupted ? "Overclock.StepInterrupted" : stable ? "Overclock.StepStable" : "Overclock.StepFailed");
            await AnalyzeAsync(false);
        }

        async Task RestoreAsync(bool mine)
        {
            var g = selectedGpu;
            if (runner.IsBusy || g == null) return;
            var r = MacmApplyResult.NotAvailable;
            testing = null; TuneTestText = ""; // what was being tried is over
            if (await Op(() => { ctx.GpuFan?.Stop(); r = mine ? ctx.GpuStepper.RestoreMine(g) : ctx.GpuStepper.RestoreFactory(g); if (lockRangeOf == g.GpuId) ctx.GpuLocks?.Reset(g.GpuId, lockRange); }))
                Summary = r == MacmApplyResult.Applied ? loc.Text("Overclock.Restored") : string.Format(loc.Text("Overclock.RestoreFailed"), DescribeRevert(r));
            await AnalyzeAsync(false);
        }

        async Task MemoryAsync(bool apply)
        {
            if (runner.IsBusy || scan == null) return;
            var changes = new List<IChange>();
            if (!apply || scan.Checks.Contains(MemoryCheck.PagingDisabled) || scan.Checks.Contains(MemoryCheck.PagingFixedSmall)) changes.Add(new PagingFilesChange(ctx.Registry));
            if (!apply || scan.Checks.Contains(MemoryCheck.CompressionOff)) changes.Add(new MemoryCompressionChange(ctx.Commands));
            if (changes.Count == 0) return;
            // Undo can turn the page file or compression off again: it asks first, and no answer touches nothing.
            if (!apply && scan.UndoRisky && (confirm == null || !confirm(loc.Text("Overclock.Mem.ConfirmUndo")))) return;
            // Both changes need a restart to show; the original is saved by the engine, so Undo can put it back.
            if (await Op(() => { foreach (var c in changes) { if (apply) ctx.Engine.SetValue(c, c.DefaultValue, "overclock"); else ctx.Engine.RevertValue(c, "overclock"); } }))
                Summary = loc.Text(apply ? "Overclock.Mem.Applied" : "Overclock.Mem.Undone");
            await AnalyzeAsync(true);
        }
    }
}
