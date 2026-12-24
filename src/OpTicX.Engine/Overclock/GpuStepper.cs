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

        /// <summary>The limits of this PC, read by RefreshLimits. Null = no limit other than the card's own range.</summary>
        public Func<OpTicX.Engine.Analysis.ThermalState> Thermal { get; set; }
        GpuLimits _limits = new GpuLimits();
        public bool RecentErrors { get; private set; }

        /// <summary>Reads the event log: call it off the UI thread.</summary>
        public void RefreshLimits()
        {
            if (Thermal == null) return;
            RecentErrors = _events.CrashSince(_utcNow().AddDays(-7));
            _limits = GpuLimits.For(Thermal(), RecentErrors);
        }

        /// <summary>Highest value OpTicX goes to on its own: this PC's limit, lowered to the last stable value after a failed step, never past the card's range.</summary>
        public int Limit(MacmGpu gpu, string key)
        {
            var c = gpu.Control(key);
            if (key == "ThermalLimit") return c.Default; // never raised
            var failed = State(gpu.GpuId).Steps.LastOrDefault(s => s.Status == StepStatus.Failed && s.Previous.ContainsKey(key));
            if (failed != null) return failed.Previous[key];
            if (Thermal == null) return c.Max;
            if (key == "PowerLimit") return _limits.MaxPower ? c.Max : c.Default;
            return (int)Math.Min(c.Max, (long)c.Default + (key.StartsWith("Core", StringComparison.Ordinal) ? _limits.CoreKhz : _limits.MemoryKhz));
        }

        /// <summary>Steps are left inside the card's range but the PC's limit stops them.</summary>
        public bool StoppedByLimit(MacmGpu gpu, bool isLaptop, bool onBattery) =>
            !State(gpu.GpuId).PastLimit && Next(gpu, isLaptop, onBattery) == null && Next(gpu, isLaptop, onBattery, true) != null;

        public void GoPastLimit(string gpuId) { State(gpuId).PastLimit = true; Save(); Log("overclock | " + gpuId + " | past the limit by the user"); }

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

        /// <summary>Puts in each curve the MHz the card really uses. reread: Afterburner has just read the curve again, so one without offsets is the factory one and is remembered.</summary>
        public void SettleCurves(MacmSnapshot snap, bool reread, Func<string, int?> topKhz)
        {
            foreach (var g in snap.Gpus.Where(x => x.Curve.Count > 0))
            {
                var st = State(g.GpuId); var raw = g.Curve;
                if (reread && !g.CurveOn && g.CoreBoost.Value == 0 && raw.All(p => p.OffsetKhz == 0))
                {
                    // It moves a step or two with the temperature: not worth writing every time.
                    if (st.FactoryCurve?.Count != raw.Count || raw.Where((p, i) => Math.Abs(p.Khz - st.FactoryCurve[i]) > 20000).Any()) { st.FactoryCurve = raw.Select(p => p.Khz).ToList(); Save(); }
                    continue;
                }
                g.Curve = GpuCurve.Settle(g, st.FactoryCurve, topKhz(g.GpuId));
                var said = "overclock | " + g.GpuId + " | curve | " + (g.CurveOn ? "on" : "off") + ", highest " + g.Curve.Max(p => p.Khz) / 1000 + " MHz, Afterburner gives " + (reread ? "" : "(not read again) ") + raw.Max(p => p.Khz) / 1000;
                if (g.CurveOn && said != _curveSaid) Log(_curveSaid = said);
            }
        }
        string _curveSaid;

        /// <summary>The voltage the automatic undervolt must stay above. One still written down as being tried means the PC did not survive it.</summary>
        public int UndervoltFloor(string gpuId)
        {
            var st = State(gpuId);
            if (st.UndervoltTrying is int hung) { st.UndervoltFloor = Math.Max(st.UndervoltFloor, hung); st.UndervoltTrying = null; Save(); Log("undervolt | " + gpuId + " | the PC did not survive " + hung / 1000.0 + " mV"); }
            return st.UndervoltFloor;
        }
        public void UndervoltTrying(string gpuId, int? uv) { var st = State(gpuId); if (st.UndervoltTrying == uv) return; st.UndervoltTrying = uv; Save(); }
        public bool CrashSince(DateTime utc) { try { return _events?.CrashSince(utc) == true; } catch (Exception e) { Log("overclock | events not read | " + e.Message); return false; } }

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
            foreach (var key in new[] { "CoreBoost", "MemoryBoost", "CoreClock", "MemoryClock", "PowerLimit", "ThermalLimit", "CoreVoltage", "MemoryVoltage", "AuxVoltage" })
            {
                var c = g.Control(key);
                if (c == null || !c.Available) continue;
                if ((key == "CoreClock" && g.CoreBoost.Available) || (key == "MemoryClock" && g.MemoryBoost.Available)) continue;
                yield return new KeyValuePair<string, GpuControl>(key, c);
            }
        }

        public StepProposal Next(MacmGpu gpu, bool isLaptop, bool onBattery) => Next(gpu, isLaptop, onBattery, State(gpu.GpuId).PastLimit);

        StepProposal Next(MacmGpu gpu, bool isLaptop, bool onBattery, bool past)
        {
            if (gpu.CurveOn) return null; // steps move the whole card and would take the user's curve off
            if (onBattery) return null; // any PC on battery: desktops report AC 1 or 255, so this only blocks a real battery
            var st = State(gpu.GpuId);
            if (st.Steps.Any(s => s.Status == StepStatus.Testing)) return null;

            // An interrupted limits step never got judged: propose it again.
            if (!isLaptop && !st.Steps.Any(s => s.Kind == StepKind.Limits && s.Status != StepStatus.Interrupted))
            {
                var v = new Dictionary<string, int>();
                // The temperature limit is never raised.
                var c = gpu.PowerLimit;
                var top = past ? c.Max : Limit(gpu, "PowerLimit");
                if (c.Available && top > c.Value) v["PowerLimit"] = top;
                if (v.Count > 0) return new StepProposal { Kind = StepKind.Limits, Values = v };
            }
            if (!st.CoreDone)
            {
                var p = Clock(StepKind.CoreClock, gpu.CoreBoost, gpu.CoreClock, "CoreBoost", "CoreClock", 15000, gpu, past, () => st.CoreDone = true); // NVIDIA moves the core in ~15 MHz bins, laptops too
                if (p != null) return p;
            }
            if (!st.MemoryDone)
                return Clock(StepKind.MemoryClock, gpu.MemoryBoost, gpu.MemoryClock, "MemoryBoost", "MemoryClock", isLaptop ? 25000 : 50000, gpu, past, () => st.MemoryDone = true);
            return null;
        }

        StepProposal Clock(StepKind kind, GpuControl boost, GpuControl plain, string boostKey, string plainKey, int step, MacmGpu gpu, bool past, Action done)
        {
            var c = boost.Available ? boost : plain.Available ? plain : null;
            if (c == null) return null;
            var next = (long)c.Value + step;
            if (next > c.Max) { done(); Save(); return null; }
            if (!past && next > Limit(gpu, boost.Available ? boostKey : plainKey)) return null; // not done: a new analysis may raise the limit
            return new StepProposal { Kind = kind, Values = { { boost.Available ? boostKey : plainKey, (int)next } } };
        }

        // What the card had before OpTicX touched it, once.
        static void Remember(GpuStepState st, MacmGpu gpu)
        {
            if (st.Originals.Count == 0) foreach (var kv in Usable(gpu)) st.Originals[kv.Key] = kv.Value.Value;
            if (st.OriginalCurve == null && gpu.Curve.Count > 0) st.OriginalCurve = gpu.CurveOn ? gpu.Curve.Select(p => p.OffsetKhz).ToList() : new List<int>();
            if (st.OriginalFan == null && gpu.Fan.Available) st.OriginalFan = gpu.FanAuto ? GpuSettings.AutoFan : gpu.Fan.Value;
        }

        /// <summary>The card as it is now for the same settings, to go back to them.</summary>
        public static GpuSettings Back(MacmGpu gpu, GpuSettings s)
        {
            var back = new GpuSettings { Values = s.Values.Keys.Where(k => gpu.Control(k)?.Available == true).ToDictionary(k => k, k => gpu.Control(k).Value) };
            if (s.Curve != null || gpu.CurveOn && s.Values.ContainsKey("CoreBoost"))
            {
                back.Curve = gpu.CurveOn ? gpu.Curve.Select(p => p.OffsetKhz).ToArray() : new int[0];
                if (gpu.CurveOn) back.Values.Remove("CoreBoost"); else if (gpu.CoreBoost.Available) back.Values["CoreBoost"] = gpu.CoreBoost.Value;
            }
            if (s.Fan != null) back.Fan = gpu.FanAuto ? GpuSettings.AutoFan : gpu.Fan.Value;
            return back;
        }

        /// <summary>More clock or more voltage than now somewhere: what can hang a card.</summary>
        public static bool Raises(MacmGpu gpu, GpuSettings s)
        {
            if (s.Values.Any(kv => kv.Key != "PowerLimit" && kv.Key != "ThermalLimit" && kv.Value > (gpu.Control(kv.Key)?.Value ?? int.MaxValue))) return true;
            var now = gpu.CurveOn ? gpu.Curve.Select(p => p.OffsetKhz).ToArray() : gpu.Curve.Select(p => gpu.CoreBoost.Value).ToArray();
            return s.Curve != null && (s.Curve.Length == 0 ? now.Any(o => o < 0) : s.Curve.Where((o, i) => i < now.Length && o > now[i]).Any());
        }

        /// <summary>Past what OpTicX advises for this PC.</summary>
        public bool PastLimit(MacmGpu gpu, GpuSettings s) =>
            s.Values.Any(kv => kv.Key.EndsWith("Voltage", StringComparison.Ordinal) ? kv.Value > gpu.Control(kv.Key).Default : kv.Value > Limit(gpu, kv.Key))
            || s.Curve != null && s.Curve.Length > 0 && s.Curve.Max() > Limit(gpu, "CoreBoost");

        /// <summary>Writes what the user chose by hand. The curve is read back: if Afterburner did not take it, the card goes back to what it had.</summary>
        public MacmApplyResult ApplyCustom(MacmGpu gpu, GpuSettings s, bool restoring = false)
        {
            var fresh = Fresh(gpu);
            if (fresh == null) return Gone(gpu, "custom");
            // The temperature limit is never raised.
            if (s.Values.TryGetValue("ThermalLimit", out var top) && top > Math.Max(fresh.ThermalLimit.Default, fresh.ThermalLimit.Value)) return MacmApplyResult.OutOfRange;
            var st = State(fresh.GpuId);
            if (!restoring && st.Steps.Any(x => x.Status == StepStatus.Testing)) return MacmApplyResult.Busy;
            var back = Back(fresh, s);
            if (!restoring) { Remember(st, fresh); Save(); } // before the card is touched: a hang still leaves the way back
            var r = _macm.Apply(fresh.Index, s, ApplyTimeout, fresh.GpuId);
            if (r == MacmApplyResult.Applied && s.Curve != null && s.Curve.Length > 0)
            {
                var after = Fresh(fresh);
                if (after == null || !after.CurveOn || !GpuCurve.Same(s.Curve, after.Curve.Select(p => p.OffsetKhz).ToList()))
                {
                    Log("overclock | " + fresh.GpuId + " | the curve read back is not the one written, going back | " + _macm.Apply(fresh.Index, back, ApplyTimeout, fresh.GpuId));
                    r = MacmApplyResult.NotTaken;
                }
            }
            Log("overclock | " + fresh.GpuId + " | " + (restoring ? "back" : "custom") + " | " + r);
            return r;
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
            Remember(st, gpu);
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

        /// <summary>The values and steps as they are now, to come back to after an automatic search.</summary>
        public GpuCheckpoint Checkpoint(MacmGpu gpu)
        {
            var st = State(gpu.GpuId);
            return new GpuCheckpoint { Values = Usable(gpu).ToDictionary(kv => kv.Key, kv => kv.Value.Value), Steps = st.Steps.Count, CoreDone = st.CoreDone, MemoryDone = st.MemoryDone };
        }

        /// <summary>A step of the search is still in place.</summary>
        public bool HasNew(string gpuId, GpuCheckpoint since) => State(gpuId).Steps.Skip(since.Steps).Any(s => s.Status == StepStatus.Stable);

        /// <summary>Undoes the last good step of that kind made since the checkpoint.</summary>
        public MacmApplyResult BackOff(MacmGpu gpu, StepKind kind, GpuCheckpoint since)
        {
            var t = State(gpu.GpuId).Steps.Skip(since.Steps).LastOrDefault(s => s.Kind == kind && s.Status == StepStatus.Stable);
            if (t == null) return MacmApplyResult.NotAvailable;
            t.Status = StepStatus.Testing;
            var r = MarkFailed(gpu);
            if (r != MacmApplyResult.Applied) t.Status = StepStatus.Stable;
            return r;
        }

        /// <summary>Puts back the checkpoint's values and forgets the steps made since; if they cannot be written, the steps stay on record.</summary>
        public MacmApplyResult GoBack(MacmGpu gpu, GpuCheckpoint to)
        {
            var st = State(gpu.GpuId);
            if (st.Steps.Count == to.Steps) return MacmApplyResult.Applied; // nothing was changed
            var fresh = Fresh(gpu);
            if (fresh == null) return Gone(gpu, "search undone");
            var r = _macm.Apply(fresh.Index, new Dictionary<string, int>(to.Values), ApplyTimeout, fresh.GpuId);
            if (r == MacmApplyResult.Applied)
            {
                st.Steps.RemoveRange(to.Steps, st.Steps.Count - to.Steps); st.CoreDone = to.CoreDone; st.MemoryDone = to.MemoryDone;
                Save();
            }
            Log("overclock | " + gpu.GpuId + " | search undone | " + r);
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

        /// <summary>Applies one of the five profiles (GpuProfiles.For) right away; the values before it stay as "mine" for RestoreMine.</summary>
        public MacmApplyResult ApplyProfile(MacmGpu gpu, int slot)
        {
            var fresh = Fresh(gpu);
            if (fresh == null) return Gone(gpu, "profile");
            var verified = GpuProfiles.Verified(State(fresh.GpuId));
            if (verified == null) return MacmApplyResult.NotAvailable;
            var values = GpuProfiles.For(fresh, verified, slot);
            if (values.Count == 0) return MacmApplyResult.NotAvailable;
            var st = State(fresh.GpuId);
            Remember(st, fresh);
            var r = _macm.Apply(fresh.Index, values, ApplyTimeout, fresh.GpuId);
            Save();
            Log("overclock | " + fresh.GpuId + " | profile " + slot + " " + string.Join(", ", values.Select(kv => kv.Key + "=" + kv.Value)) + " | " + r);
            return r;
        }

        public MacmApplyResult RestoreMine(MacmGpu gpu) => Restore(gpu, false);
        public MacmApplyResult RestoreFactory(MacmGpu gpu) => Restore(gpu, true);

        MacmApplyResult Restore(MacmGpu gpu, bool factory)
        {
            var st = State(gpu.GpuId);
            var fresh = Fresh(gpu);
            if (fresh == null) return Gone(gpu, "restore");
            var values = factory ? Usable(fresh).ToDictionary(kv => kv.Key, kv => kv.Value.Default) : st.Originals;
            var put = new GpuSettings { Values = new Dictionary<string, int>(values) };
            if (fresh.HasCurve && fresh.Curve.Count > 0 && (fresh.CurveOn || !factory && st.OriginalCurve?.Count > 0))
            {
                var mine = factory || st.OriginalCurve?.Count != fresh.Curve.Count ? new int[0] : st.OriginalCurve.ToArray();
                put.Curve = mine; if (mine.Length > 0) put.Values.Remove("CoreBoost");
            }
            if (fresh.Fan.Available) { var fan = factory ? GpuSettings.AutoFan : st.OriginalFan; if (fan != null && (fan != GpuSettings.AutoFan || !fresh.FanAuto)) put.Fan = fan; }
            var r = values.Count == 0 ? MacmApplyResult.NotAvailable : _macm.Apply(fresh.Index, put, ApplyTimeout, fresh.GpuId);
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
