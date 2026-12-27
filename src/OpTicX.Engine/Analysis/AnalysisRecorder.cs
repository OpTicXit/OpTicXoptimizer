using System;
using System.Collections.Generic;
using System.Linq;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Analysis
{
    /// <summary>
    /// Turns one-second samples into a PcAnalysis. It only counts and decides; whoever owns it makes the load and feeds the samples.
    /// Short: 30 s idle, then 60 s of load. Play: runs until the user stops it, and needs 5 minutes of load.
    /// </summary>
    public class AnalysisRecorder
    {
        public const int IdleSeconds = 30, LoadSeconds = 60, PlaySeconds = 300;
        const int CpuInUse = 20; // % of its time while playing: a game rarely fills every core
        const int Window = 10; // a temperature counts only when it holds for 10 samples
        readonly List<LiveSample> _idle = new List<LiveSample>(), _load = new List<LiveSample>();
        // Per GPU name: temperatures while that GPU was really working, and the lowest one seen.
        readonly Dictionary<string, List<double>> _gpuLoad = new Dictionary<string, List<double>>();
        double? _cpuMin, _gpuMin;
        int _worked;

        public AnalysisRecorder(AnalysisMode mode) { Mode = mode; }

        public AnalysisMode Mode { get; }
        public AnalysisStop Stop { get; private set; }
        public bool Loading => Mode == AnalysisMode.Short && _idle.Count >= IdleSeconds && Stop == AnalysisStop.None;
        public int SecondsLeft => Mode == AnalysisMode.Short ? IdleSeconds + LoadSeconds - _idle.Count - _load.Count : Math.Max(0, PlaySeconds - _worked);
        public bool EnoughData => Mode == AnalysisMode.Short ? _load.Count >= LoadSeconds : _worked >= PlaySeconds;

        /// <summary>Feeds one sample. The test is over once Stop is not None.</summary>
        public void Add(LiveSample s, bool onBattery)
        {
            if (Stop != AnalysisStop.None || s == null) return;
            var cpuC = s.Sensors?.CpuTempC;
            var gpus = (s.Sensors?.Gpus ?? new List<GpuSensors>()).Where(g => g.TempC.HasValue).ToList();
            if (cpuC.HasValue && !(cpuC >= _cpuMin)) _cpuMin = cpuC;
            foreach (var g in gpus) if (!(g.TempC >= _gpuMin)) _gpuMin = g.TempC;

            var busyCpu = s.Cpu >= (Mode == AnalysisMode.Short ? 60 : CpuInUse);
            var busyGpu = false;
            var wasLoading = Mode == AnalysisMode.Play || Loading;
            if (wasLoading)
                foreach (var g in gpus.Where(g => g.LoadPercent >= 60))
                {
                    busyGpu = true;
                    if (!_gpuLoad.TryGetValue(g.Name ?? "", out var l)) _gpuLoad[g.Name ?? ""] = l = new List<double>();
                    l.Add(g.TempC.Value);
                }
            if (Mode == AnalysisMode.Short) (wasLoading ? _load : _idle).Add(s);
            else if (busyCpu || busyGpu) { _worked++; _load.Add(s); if (_load.Count > 3600) _load.RemoveAt(0); }

            if (cpuC >= ThermalRules.CpuStopC && Mode == AnalysisMode.Short) Stop = AnalysisStop.CpuTooHot;
            else if (gpus.Any(g => g.TempC >= ThermalRules.GpuStopC) && Mode == AnalysisMode.Short) Stop = AnalysisStop.GpuTooHot;
            else if (onBattery) Stop = AnalysisStop.Unplugged;
            else if (Mode == AnalysisMode.Short && _load.Count >= LoadSeconds) Stop = AnalysisStop.Finished;
        }

        public void Cancel() { if (Stop == AnalysisStop.None) Stop = AnalysisStop.Cancelled; }
        /// <summary>The user ends a play session.</summary>
        public void Finish() { if (Stop == AnalysisStop.None) Stop = EnoughData ? AnalysisStop.Finished : AnalysisStop.Cancelled; }

        /// <summary>Null when the test was cancelled, unplugged or too short. Too hot is a result: the PC is hot.</summary>
        public PcAnalysis Result(string hardwareId, DateTime nowUtc)
        {
            if (Stop != AnalysisStop.Finished && Stop != AnalysisStop.CpuTooHot && Stop != AnalysisStop.GpuTooHot) return null;
            var a = new PcAnalysis { AtUtc = nowUtc, Mode = Mode, Stop = Stop, Hardware = hardwareId };
            a.CpuIdleC = _cpuMin; a.GpuIdleC = _gpuMin;
            a.CpuLoadC = Sustained(_load.Where(s => s.Sensors?.CpuTempC != null && s.Cpu >= CpuInUse).Select(s => s.Sensors.CpuTempC.Value).ToList());
            a.GpuLoadC = _gpuLoad.Values.Select(Sustained).Max();
            if (Mode == AnalysisMode.Short && _load.Count >= 3 * Window)
            {
                double? Mhz(IEnumerable<LiveSample> x) { var v = x.Where(s => s.Sensors?.CpuMhz != null).Select(s => s.Sensors.CpuMhz.Value).ToList(); return v.Count == 0 ? (double?)null : v.Average(); }
                var start = Mhz(_load.Take(Window)); a.CpuMhz = Mhz(_load.Skip(_load.Count - Window));
                // Power limits lower the clock too: only a drop on a hot processor is put down to heat.
                a.CpuThrottled = a.CpuMhz < start * 0.85 && a.CpuLoadC >= 85;
            }
            a.Cpu = Stop == AnalysisStop.CpuTooHot ? ThermalState.Hot : ThermalRules.Cpu(a.CpuIdleC, a.CpuLoadC, a.CpuThrottled);
            a.Gpu = Stop == AnalysisStop.GpuTooHot ? ThermalState.Hot : ThermalRules.Gpu(a.GpuLoadC);
            if (Stop == AnalysisStop.CpuTooHot) a.CpuLoadC = Math.Max(a.CpuLoadC ?? 0, ThermalRules.CpuStopC);
            if (Stop == AnalysisStop.GpuTooHot) a.GpuLoadC = Math.Max(a.GpuLoadC ?? 0, ThermalRules.GpuStopC);
            return a;
        }

        // Highest average of 10 samples in a row: one spike does not decide.
        static double? Sustained(List<double> v)
        {
            if (v.Count < Window) return null;
            double sum = v.Take(Window).Sum(), best = sum;
            for (var i = Window; i < v.Count; i++) { sum += v[i] - v[i - Window]; best = Math.Max(best, sum); }
            return Math.Round(best / Window, 1);
        }
    }
}
