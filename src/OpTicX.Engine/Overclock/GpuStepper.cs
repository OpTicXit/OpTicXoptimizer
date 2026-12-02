using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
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

        // Temp file in the same folder, flushed to disk, then swapped in (like BackupStore): a power cut never leaves half a state file.
        void Save()
        {
            var tmp = _file + ".tmp";
            try
            {
                _ensureDir(Path.GetDirectoryName(_file));
                var yaml = new SerializerBuilder().WithNamingConvention(HyphenatedNamingConvention.Instance).Build().Serialize(Load());
                using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    var bytes = new UTF8Encoding(false).GetBytes(yaml);
                    fs.Write(bytes, 0, bytes.Length);
                    fs.Flush(true);
                }
                if (File.Exists(_file)) File.Replace(tmp, _file, null);
                else File.Move(tmp, _file);
            }
            catch (Exception ex)
            {
                try { File.Delete(tmp); } catch { }
                Log("overclock | state file not saved | " + ex.Message);
            }
        }

        // The GPU as Afterburner shows it right now, found by id: null when it is gone (or Afterburner is closed).
        MacmGpu Fresh(MacmGpu gpu)
        {
            var s = _macm.Read();
            return s.State == MacmState.Ready ? s.Gpus.FirstOrDefault(g => g.GpuId == gpu.GpuId) : null;
        }

        MacmApplyResult Gone(MacmGpu gpu, string what)
        {
            Log("overclock | " + gpu.GpuId + " | " + what + " | GPU no longer in Afterburner, nothing written");
            return MacmApplyResult.GpuChanged;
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
            if (onBattery) return null; // any PC on battery: desktops report AC 1 or 255, so this only blocks a real battery
            var st = State(gpu.GpuId);
            if (st.Steps.Any(s => s.Status == StepStatus.Testing)) return null;

            // An interrupted limits step never got judged: propose it again.
            if (!isLaptop && !st.Steps.Any(s => s.Kind == StepKind.Limits && s.Status != StepStatus.Interrupted))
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
                var p = Clock(StepKind.CoreClock, gpu.CoreBoost, gpu.CoreClock, "CoreBoost", "CoreClock", 15000, () => st.CoreDone = true); // NVIDIA moves the core in ~15 MHz bins, laptops too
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
            // The caller's read may be stale (values changed in Afterburner, GPUs reordered): work on what is there now.
            var fresh = Fresh(gpu);
            if (fresh == null) return Gone(gpu, "step");
            gpu = fresh;
            var p = Next(gpu, isLaptop, onBattery);
            if (p == null) return MacmApplyResult.NotAvailable;
            var st = State(gpu.GpuId);
            if (st.Originals.Count == 0)
                foreach (var kv in Usable(gpu)) st.Originals[kv.Key] = kv.Value.Value;
            var r = _macm.Apply(gpu.Index, p.Values, ApplyTimeout, gpu.GpuId);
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
            // Previous holds every key of a step this version wrote; an older or hand-edited state falls back to the Originals.
            var back = new Dictionary<string, int>();
            foreach (var k in t.Values.Keys)
            {
                if (t.Previous.TryGetValue(k, out var old) || st.Originals.TryGetValue(k, out old)) { back[k] = old; continue; }
                Log("overclock | " + gpu.GpuId + " | step " + t.Kind + " has no value to go back to for " + k + ", still testing");
                return MacmApplyResult.NotAvailable;
            }
            var r = MacmApplyResult.Applied;
            if (back.Count > 0)
            {
                var fresh = Fresh(gpu);
                r = fresh == null ? Gone(gpu, "revert") : _macm.Apply(fresh.Index, back, ApplyTimeout, fresh.GpuId);
            }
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

        // After a normal restart Afterburner is back at factory: a Testing step whose values are no longer set is over, with nothing to write back.
        // Pass a fresh read. Returns the GPUs whose step ended this way.
        public List<string> CheckReset(IEnumerable<MacmGpu> gpus)
        {
            var found = new List<string>();
            foreach (var g in gpus)
            {
                var t = State(g.GpuId).Steps.LastOrDefault(s => s.Status == StepStatus.Testing);
                if (t == null || t.Values.All(kv => g.Control(kv.Key)?.Value == kv.Value)) continue;
                t.Status = StepStatus.Interrupted;
                found.Add(g.GpuId);
                Log("overclock | " + g.GpuId + " | step " + t.Kind + " values no longer set (restart?), interrupted without writing");
            }
            if (found.Count > 0) Save();
            return found;
        }

        public MacmApplyResult RestoreMine(MacmGpu gpu) => Restore(gpu, false);
        public MacmApplyResult RestoreFactory(MacmGpu gpu) => Restore(gpu, true);

        MacmApplyResult Restore(MacmGpu gpu, bool factory)
        {
            var st = State(gpu.GpuId);
            var fresh = Fresh(gpu);
            if (fresh == null) return Gone(gpu, "restore");
            var values = factory ? Usable(fresh).ToDictionary(kv => kv.Key, kv => kv.Value.Default) : st.Originals;
            var r = values.Count == 0 ? MacmApplyResult.NotAvailable : _macm.Apply(fresh.Index, new Dictionary<string, int>(values), ApplyTimeout, fresh.GpuId);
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
