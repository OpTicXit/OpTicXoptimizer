using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using OpTicX.Engine.Overclock.Macm;
using OpTicX.Engine.SystemAccess;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace OpTicX.Engine.Overclock
{
    public class GpuStepper
    {
        static readonly TimeSpan ApplyTimeout = TimeSpan.FromSeconds(5);
        readonly MacmClient _macm;
        readonly IStabilityEvents _events;
        readonly string _file;
        readonly Action<string> _log;
        readonly Func<DateTime> _utcNow;
        readonly Action<string> _ensureDir;
        List<GpuStepState> _states;

        public GpuStepper(MacmClient macm, IStabilityEvents events, string stateFile, Action<string> log, Func<DateTime> utcNow, Action<string> ensureDir = null)
        {
            _macm = macm; _events = events; _file = stateFile; _utcNow = utcNow;
            _log = log ?? (_ => { });
            _ensureDir = ensureDir ?? SecureDataDirectory.Ensure;
        }

        void Log(string s) { try { _log(s); } catch { } }

        List<GpuStepState> Load()
        {
            if (_states != null) return _states;
            _states = new List<GpuStepState>();
            try
            {
                _ensureDir(Path.GetDirectoryName(_file));
                if (File.Exists(_file))
                {
                    var l = new DeserializerBuilder().WithNamingConvention(HyphenatedNamingConvention.Instance).Build()
                        .Deserialize<List<GpuStepState>>(File.ReadAllText(_file));
                    if (l != null) _states = l.Where(s => s != null && s.GpuId != null).ToList();
                    foreach (var st in _states)
                    {
                        // Hand-edited YAML may leave these null.
                        st.Originals = st.Originals ?? new Dictionary<string, int>();
                        st.Steps = (st.Steps ?? new List<GpuStep>()).Where(x => x != null).ToList();
                        foreach (var step in st.Steps)
                        {
                            step.Values = step.Values ?? new Dictionary<string, int>();
                            step.Previous = step.Previous ?? new Dictionary<string, int>();
                            step.AppliedUtc = DateTime.SpecifyKind(step.AppliedUtc, DateTimeKind.Utc);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log("overclock | state file unreadable, starting empty | " + ex.Message);
                _states = new List<GpuStepState>();
                // Keep the unreadable file (and its Originals) before the first save overwrites it.
                try { if (File.Exists(_file) && !File.Exists(_file + ".bak")) File.Copy(_file, _file + ".bak"); }
                catch (Exception e2) { Log("overclock | state backup failed | " + e2.Message); }
            }
            return _states;
        }

        void Save()
        {
            try
            {
                _ensureDir(Path.GetDirectoryName(_file));
                File.WriteAllText(_file, new SerializerBuilder().WithNamingConvention(HyphenatedNamingConvention.Instance).Build().Serialize(Load()));
            }
            catch (Exception ex) { Log("overclock | state file not saved | " + ex.Message); }
        }

        public GpuStepState State(string gpuId)
        {
            var l = Load();
            var s = l.FirstOrDefault(x => x.GpuId == gpuId);
            if (s == null) { s = new GpuStepState { GpuId = gpuId }; l.Add(s); }
            return s;
        }

        // Plain clocks are off limits when the matching boost exists (same rule as MacmClient).
        static IEnumerable<KeyValuePair<string, GpuControl>> Usable(MacmGpu g)
        {
            foreach (var key in new[] { "CoreBoost", "MemoryBoost", "CoreClock", "MemoryClock", "PowerLimit", "ThermalLimit" })
            {
                var c = g.Control(key);
                if (c == null || !c.Available) continue;
                if ((key == "CoreClock" && g.CoreBoost.Available) || (key == "MemoryClock" && g.MemoryBoost.Available)) continue;
                yield return new KeyValuePair<string, GpuControl>(key, c);
            }
        }

        public StepProposal Next(MacmGpu gpu, bool isLaptop, bool onBattery)
        {
            if (isLaptop && onBattery) return null;
            var st = State(gpu.GpuId);
            if (st.Steps.Any(s => s.Status == StepStatus.Testing)) return null;

            if (!isLaptop && !st.Steps.Any(s => s.Kind == StepKind.Limits))
            {
                var v = new Dictionary<string, int>();
                foreach (var key in new[] { "PowerLimit", "ThermalLimit" })
                {
                    var c = gpu.Control(key);
                    if (c.Available && c.Max > c.Value) v[key] = c.Max;
                }
                if (v.Count > 0) return new StepProposal { Kind = StepKind.Limits, Values = v };
            }
            if (!st.CoreDone)
            {
                var p = Clock(StepKind.CoreClock, gpu.CoreBoost, gpu.CoreClock, "CoreBoost", "CoreClock", isLaptop ? 7500 : 15000, () => st.CoreDone = true);
                if (p != null) return p;
            }
            if (!st.MemoryDone)
                return Clock(StepKind.MemoryClock, gpu.MemoryBoost, gpu.MemoryClock, "MemoryBoost", "MemoryClock", isLaptop ? 25000 : 50000, () => st.MemoryDone = true);
            return null;
        }

        StepProposal Clock(StepKind kind, GpuControl boost, GpuControl plain, string boostKey, string plainKey, int step, Action done)
        {
            var c = boost.Available ? boost : plain.Available ? plain : null;
            if (c == null) return null;
            var next = (long)c.Value + step;
            if (next > c.Max) { done(); Save(); return null; }
            return new StepProposal { Kind = kind, Values = { { boost.Available ? boostKey : plainKey, (int)next } } };
        }

        public MacmApplyResult ApplyNext(MacmGpu gpu, bool isLaptop, bool onBattery, StartupApply startup)
        {
            if (startup == StartupApply.On)
            {
                Log("overclock | " + gpu.GpuId + " | desactiva aplicar al iniciar en Afterburner");
                return MacmApplyResult.NotAvailable;
            }
            var p = Next(gpu, isLaptop, onBattery);
            if (p == null) return MacmApplyResult.NotAvailable;
            var st = State(gpu.GpuId);
            if (st.Originals.Count == 0)
                foreach (var kv in Usable(gpu)) st.Originals[kv.Key] = kv.Value.Value;
            var r = _macm.Apply(gpu.Index, p.Values, ApplyTimeout);
            if (r == MacmApplyResult.Applied)
                st.Steps.Add(new GpuStep { Kind = p.Kind, Values = new Dictionary<string, int>(p.Values), Previous = p.Values.Keys.ToDictionary(k => k, k => gpu.Control(k).Value), Status = StepStatus.Testing, AppliedUtc = _utcNow() });
            Save();
            Log("overclock | " + gpu.GpuId + " | step " + p.Kind + " " + string.Join(", ", p.Values.Select(kv => kv.Key + "=" + kv.Value)) + " | " + r);
            return r;
        }

        public void MarkStable(string gpuId)
        {
            var t = State(gpuId).Steps.LastOrDefault(s => s.Status == StepStatus.Testing);
            if (t == null) return;
            t.Status = StepStatus.Stable;
            Save();
            Log("overclock | " + gpuId + " | step " + t.Kind + " stable");
        }

        public MacmApplyResult MarkFailed(MacmGpu gpu) => Close(gpu, StepStatus.Failed);

        // Needs the GPU (not just its id) to write the old values back; the setting does not become Done.
        public MacmApplyResult MarkInterrupted(MacmGpu gpu) => Close(gpu, StepStatus.Interrupted);

        // The step closes only when the old values are back (or there is nothing to put back); otherwise it stays Testing so a retry or CheckCrashes can try again.
        MacmApplyResult Close(MacmGpu gpu, StepStatus status)
        {
            var st = State(gpu.GpuId);
            var t = st.Steps.LastOrDefault(s => s.Status == StepStatus.Testing);
            if (t == null) return MacmApplyResult.NotAvailable;
            var r = t.Previous.Count == 0 ? MacmApplyResult.Applied : _macm.Apply(gpu.Index, new Dictionary<string, int>(t.Previous), ApplyTimeout);
            if (r != MacmApplyResult.Applied)
            {
                Log("overclock | " + gpu.GpuId + " | step " + t.Kind + " revert not applied, still testing | " + r);
                return r;
            }
            t.Status = status;
            if (status == StepStatus.Failed)
            {
                if (t.Kind == StepKind.CoreClock) st.CoreDone = true;
                if (t.Kind == StepKind.MemoryClock) st.MemoryDone = true;
            }
            Save();
            Log("overclock | " + gpu.GpuId + " | step " + t.Kind + " " + status + " | reverted");
            return r;
        }

        // One entry per GPU where a crash was found: the revert result (not Applied = the step is still Testing).
        public List<KeyValuePair<string, MacmApplyResult>> CheckCrashes(IEnumerable<MacmGpu> gpus)
        {
            var found = new List<KeyValuePair<string, MacmApplyResult>>();
            foreach (var g in gpus)
            {
                var t = State(g.GpuId).Steps.LastOrDefault(s => s.Status == StepStatus.Testing);
                if (t == null || !_events.CrashSince(t.AppliedUtc)) continue;
                Log("overclock | " + g.GpuId + " | crash after step " + t.Kind);
                found.Add(new KeyValuePair<string, MacmApplyResult>(g.GpuId, MarkFailed(g)));
            }
            return found;
        }

        public MacmApplyResult RestoreMine(MacmGpu gpu) => Restore(gpu, State(gpu.GpuId).Originals);
        public MacmApplyResult RestoreFactory(MacmGpu gpu) => Restore(gpu, Usable(gpu).ToDictionary(kv => kv.Key, kv => kv.Value.Default));

        MacmApplyResult Restore(MacmGpu gpu, Dictionary<string, int> values)
        {
            var st = State(gpu.GpuId);
            var r = values.Count == 0 ? MacmApplyResult.NotAvailable : _macm.Apply(gpu.Index, new Dictionary<string, int>(values), ApplyTimeout);
            // A restore that took effect ends any test in progress (history stays); a failed one leaves it Testing.
            if (r == MacmApplyResult.Applied || values.Count == 0)
            {
                foreach (var s in st.Steps.Where(s => s.Status == StepStatus.Testing)) s.Status = StepStatus.Interrupted;
                Save();
            }
            Log("overclock | " + gpu.GpuId + " | restore | " + r);
            return r;
        }
    }
}
