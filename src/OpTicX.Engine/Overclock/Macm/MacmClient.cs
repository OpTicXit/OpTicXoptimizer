using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace OpTicX.Engine.Overclock.Macm
{
    public class GpuControl
    {
        public string Id;
        public int Value, Min, Max, Default;
        public int Field; // entry field index of Cur
        public bool Available;
    }

    public struct VfPoint { public int Uv, Khz, OffsetKhz; }

    public class MacmGpu
    {
        public int Index;
        public string GpuId;
        public int Flags;
        public GpuControl CoreBoost, MemoryBoost, CoreClock, MemoryClock, PowerLimit, ThermalLimit, CoreVoltage, MemoryVoltage, AuxVoltage;
        /// <summary>Value in %, only meaningful when the fan is not automatic.</summary>
        public GpuControl Fan;
        public bool FanAuto = true;
        /// <summary>The voltage/frequency curve, empty when the card or Afterburner does not offer it.</summary>
        public IReadOnlyList<VfPoint> Curve = new VfPoint[0];
        public bool HasCurve, CurveOn;

        public GpuControl Control(string key)
        {
            switch (key)
            {
                case "CoreBoost": return CoreBoost;
                case "MemoryBoost": return MemoryBoost;
                case "CoreClock": return CoreClock;
                case "MemoryClock": return MemoryClock;
                case "PowerLimit": return PowerLimit;
                case "ThermalLimit": return ThermalLimit;
                case "CoreVoltage": return CoreVoltage;
                case "MemoryVoltage": return MemoryVoltage;
                case "AuxVoltage": return AuxVoltage;
                default: return null;
            }
        }

        public IEnumerable<GpuControl> Controls => new[] { CoreBoost, MemoryBoost, CoreClock, MemoryClock, PowerLimit, ThermalLimit };
    }

    public enum MacmState { NotRunning, Incompatible, Ready }

    public class MacmSnapshot
    {
        public MacmState State;
        public int Version;
        public List<MacmGpu> Gpus = new List<MacmGpu>();
        public string Reason;
    }

    // NotTaken: Afterburner answered but the card does not have what was written; it was put back.
    // GpuChanged: the GPU is gone or another GPU sits at its index now; nothing was written.
    public enum MacmApplyResult { Applied, Busy, Timeout, OutOfRange, NotAvailable, Incompatible, GpuChanged, NotTaken }

    public class MacmClient
    {
        const int PollMs = 100;
        readonly Func<IMacmView> _open;
        readonly Action<string> _log;
        readonly Action<int> _sleep;

        public MacmClient(Func<IMacmView> open, Action<string> log, Action<int> sleep = null)
        {
            _open = open;
            _log = log ?? (_ => { });
            _sleep = sleep ?? Thread.Sleep;
        }

        // Open, use, dispose: no handle is kept between calls.
        public MacmSnapshot Read()
        {
            try
            {
                using (var v = _open())
                    return Parse(v);
            }
            // The block belongs to another process: an access error or a torn read is shown as Incompatible, never as a blank page.
            catch (Exception e)
            {
                try { _log("macm | read failed | " + e.Message); } catch { }
                return Bad("cannot read Afterburner shared memory: " + e.Message);
            }
        }

        static MacmSnapshot Bad(string reason, int version = 0) => new MacmSnapshot { State = MacmState.Incompatible, Reason = reason, Version = version };

        // Every offset is checked against Length before it is read: the block belongs to another process.
        static MacmSnapshot Parse(IMacmView v)
        {
            if (v == null) return new MacmSnapshot { State = MacmState.NotRunning, Reason = "Afterburner shared memory not found" };
            var len = v.Length;
            if (len < MacmLayout.MinHeaderSize) return Bad("block too small");
            var sig = v.ReadInt32(0);
            if (sig != MacmLayout.Signature) return Bad("bad signature 0x" + sig.ToString("X"));
            var version = v.ReadInt32(MacmLayout.OffVersion);
            if ((version >> 16) != 2) return Bad("unsupported version 0x" + version.ToString("X"), version);
            var headerSize = v.ReadInt32(MacmLayout.OffHeaderSize);
            var n = v.ReadInt32(MacmLayout.OffNumEntries);
            var entrySize = v.ReadInt32(MacmLayout.OffEntrySize);
            if (headerSize < MacmLayout.MinHeaderSize) return Bad("bad header size " + headerSize, version);
            if (n < 1 || n > MacmLayout.MaxEntries) return Bad("bad GPU count " + n, version);
            if (entrySize < MacmLayout.MinEntrySize) return Bad("bad entry size " + entrySize, version);
            if ((long)headerSize + (long)n * entrySize > len) return Bad("entries do not fit in the block", version);

            var minor = version & 0xFFFF;
            var s = new MacmSnapshot { State = MacmState.Ready, Version = version };
            for (var i = 0; i < n; i++)
            {
                var b = headerSize + i * entrySize;
                var flags = v.ReadInt32(b);
                GpuControl C(string id, int field, int flag, bool allowed = true) => new GpuControl
                {
                    Id = id,
                    Field = field,
                    Value = v.ReadInt32(b + 4 * field),
                    Min = v.ReadInt32(b + 4 * (field + 1)),
                    Max = v.ReadInt32(b + 4 * (field + 2)),
                    Default = v.ReadInt32(b + 4 * (field + 3)),
                    Available = allowed && (flags & flag) != 0,
                };
                var hasCurve = minor >= 3 && entrySize >= MacmLayout.GpuIdEntrySize && (flags & MacmLayout.FlagCurve) != 0;
                s.Gpus.Add(new MacmGpu
                {
                    Index = i,
                    Flags = flags,
                    GpuId = entrySize >= MacmLayout.GpuIdEntrySize ? v.ReadAnsi(b + MacmLayout.OffGpuId, MacmLayout.GpuIdBytes) : "GPU" + i,
                    CoreClock = C("CoreClock", MacmLayout.CoreClock, MacmLayout.FlagCoreClock),
                    MemoryClock = C("MemoryClock", MacmLayout.MemoryClock, MacmLayout.FlagMemoryClock),
                    PowerLimit = C("PowerLimit", MacmLayout.PowerLimit, MacmLayout.FlagPowerLimit),
                    CoreBoost = C("CoreBoost", MacmLayout.CoreBoost, MacmLayout.FlagCoreBoost),
                    MemoryBoost = C("MemoryBoost", MacmLayout.MemoryBoost, MacmLayout.FlagMemoryBoost),
                    ThermalLimit = C("ThermalLimit", MacmLayout.ThermalLimit, MacmLayout.FlagThermalLimit, minor >= 1),
                    CoreVoltage = C("CoreVoltage", MacmLayout.CoreVoltage, MacmLayout.FlagCoreVoltage),
                    MemoryVoltage = C("MemoryVoltage", MacmLayout.MemoryVoltage, MacmLayout.FlagMemoryVoltage),
                    AuxVoltage = C("AuxVoltage", MacmLayout.AuxVoltage, MacmLayout.FlagAuxVoltage),
                    Fan = new GpuControl
                    {
                        Id = "Fan", Field = MacmLayout.FanSpeed, Available = (flags & MacmLayout.FlagFan) != 0 && v.ReadInt32(b + 4 * MacmLayout.FanMax) > v.ReadInt32(b + 4 * MacmLayout.FanMin),
                        Value = v.ReadInt32(b + 4 * MacmLayout.FanSpeed), Min = v.ReadInt32(b + 4 * MacmLayout.FanMin), Max = v.ReadInt32(b + 4 * MacmLayout.FanMax),
                    },
                    FanAuto = (v.ReadInt32(b + 4 * MacmLayout.FanFlags) & MacmLayout.FanAuto) != 0,
                    HasCurve = hasCurve, CurveOn = hasCurve && (flags & MacmLayout.FlagCurveOn) != 0,
                    Curve = hasCurve ? Curve(v, b) : new VfPoint[0],
                });
            }
            return s;
        }

        // A count or a point that makes no sense gives no curve at all: nothing is drawn or written from it.
        static VfPoint[] Curve(IMacmView v, int entry)
        {
            var n = v.ReadInt32(entry + 4 * MacmLayout.CurveCount);
            if (n < 2 || n > MacmLayout.CurveMax) return new VfPoint[0];
            var p = new VfPoint[n];
            for (var i = 0; i < n; i++)
            {
                var at = entry + 4 * (MacmLayout.CurvePoints + 3 * i);
                p[i] = new VfPoint { Uv = v.ReadInt32(at), Khz = v.ReadInt32(at + 4), OffsetKhz = v.ReadInt32(at + 8) };
                if (p[i].Uv < 100000 || p[i].Uv > 2500000 || p[i].Khz <= 0 || p[i].Khz > 6000000 || Math.Abs((long)p[i].OffsetKhz) > 3000000 || i > 0 && p[i].Uv < p[i - 1].Uv) return new VfPoint[0];
            }
            return p;
        }

        /// <summary>Asks Afterburner to read the card's curve again (it changes a little with temperature). Changes nothing on the card.</summary>
        /// <returns>False when Afterburner did not do it: the MHz of the points may be older than their offsets.</returns>
        public bool RefreshCurve(TimeSpan timeout)
        {
            lock (_gate) try
            {
                using (var v = _open())
                {
                    var now = Parse(v);
                    if (now.State != MacmState.Ready || !now.Gpus.Any(g => g.HasCurve) || v.ReadInt32(MacmLayout.OffCommand) != 0) return false;
                    v.WriteInt32(MacmLayout.OffCommand, MacmLayout.RefreshCurveCommand);
                    for (var waited = 0; v.ReadInt32(MacmLayout.OffCommand) != 0 && waited < timeout.TotalMilliseconds; waited += PollMs) _sleep(PollMs);
                    // An Afterburner that does not know the command would leave it there and every later change would find it busy.
                    if (v.ReadInt32(MacmLayout.OffCommand) != MacmLayout.RefreshCurveCommand) return true;
                    v.WriteInt32(MacmLayout.OffCommand, 0); return false;
                }
            }
            catch (Exception e) { try { _log("macm | curve not read again | " + e.Message); } catch { } return false; }
        }

        // expectedGpuId: refuse when the entry at gpuIndex is another GPU (order changed since the caller read it).
        public MacmApplyResult Apply(int gpuIndex, IDictionary<string, int> values, TimeSpan timeout, string expectedGpuId = null) =>
            Apply(gpuIndex, new GpuSettings { Values = values == null ? new Dictionary<string, int>() : new Dictionary<string, int>(values) }, timeout, expectedGpuId);

        /// <summary>quiet: no log line when it goes well (the fan moves often).</summary>
        public MacmApplyResult Apply(int gpuIndex, GpuSettings settings, TimeSpan timeout, string expectedGpuId = null, bool quiet = false)
        {
            lock (_gate) return ApplyNow(gpuIndex, settings, timeout, expectedGpuId, quiet);
        }
        // One command at a time: going back must never find Afterburner busy with our own reading of the curve.
        readonly object _gate = new object();

        MacmApplyResult ApplyNow(int gpuIndex, GpuSettings settings, TimeSpan timeout, string expectedGpuId, bool quiet)
        {
            var values = settings.Values;
            IMacmView opened;
            try { opened = _open(); }
            catch (Exception e) { return Done(gpuIndex, null, values, null, MacmApplyResult.Incompatible, "cannot open Afterburner shared memory: " + e.Message); }
            using (var v = opened)
            {
                var snap = Parse(v);
                if (snap.State != MacmState.Ready) return Done(gpuIndex, null, values, null, MacmApplyResult.Incompatible, snap.Reason);
                var gpu = snap.Gpus.FirstOrDefault(g => g.Index == gpuIndex);
                if (gpu == null || settings.IsEmpty)
                    return Done(gpuIndex, null, values, null, MacmApplyResult.NotAvailable, "no such GPU or nothing to apply");
                if (expectedGpuId != null && gpu.GpuId != expectedGpuId)
                    return Done(gpuIndex, gpu, values, null, MacmApplyResult.GpuChanged, "entry " + gpuIndex + " is now " + gpu.GpuId + ", expected " + expectedGpuId);
                if (v.ReadInt32(MacmLayout.OffCommand) != 0) return Done(gpuIndex, gpu, values, null, MacmApplyResult.Busy, "command pending");

                // Validate everything before the first write: a rejected request leaves the block untouched.
                foreach (var kv in values)
                {
                    var c = gpu.Control(kv.Key);
                    // Plain clocks only when the GPU has no matching boost control (global constraint).
                    var shadowed = (kv.Key == "CoreClock" && gpu.CoreBoost.Available) || (kv.Key == "MemoryClock" && gpu.MemoryBoost.Available);
                    if (c == null || !c.Available || shadowed) return Done(gpuIndex, gpu, values, null, MacmApplyResult.NotAvailable, kv.Key + " not available");
                }
                foreach (var kv in values)
                {
                    var c = gpu.Control(kv.Key);
                    if (kv.Value < c.Min || kv.Value > c.Max)
                        return Done(gpuIndex, gpu, values, null, MacmApplyResult.OutOfRange, kv.Key + " outside " + c.Min + ".." + c.Max);
                }

                if (settings.Fan is int fan)
                {
                    if (!gpu.Fan.Available) return Done(gpuIndex, gpu, values, null, MacmApplyResult.NotAvailable, "fan not available");
                    if (fan != GpuSettings.AutoFan && (fan < gpu.Fan.Min || fan > gpu.Fan.Max)) return Done(gpuIndex, gpu, values, null, MacmApplyResult.OutOfRange, "fan outside " + gpu.Fan.Min + ".." + gpu.Fan.Max);
                }
                var curve = settings.Curve;
                if (curve != null && curve.Length > 0)
                {
                    if (gpu.Curve.Count != curve.Length || !gpu.CoreBoost.Available) return Done(gpuIndex, gpu, values, null, MacmApplyResult.NotAvailable, "curve not available");
                    if (values.ContainsKey("CoreBoost")) return Done(gpuIndex, gpu, values, null, MacmApplyResult.NotAvailable, "the curve and the core offset exclude each other");
                    if (curve.Any(o => o < gpu.CoreBoost.Min || o > gpu.CoreBoost.Max)) return Done(gpuIndex, gpu, values, null, MacmApplyResult.OutOfRange, "curve outside " + gpu.CoreBoost.Min + ".." + gpu.CoreBoost.Max);
                }
                // One offset for the whole card takes the curve off: with both, the curve would win.
                if (curve == null && gpu.CurveOn && values.ContainsKey("CoreBoost")) curve = new int[0];

                var entryBase = v.ReadInt32(MacmLayout.OffHeaderSize) + gpuIndex * v.ReadInt32(MacmLayout.OffEntrySize);
                var old = new List<KeyValuePair<int, int>>(); // field, value: the way back
                void Put(int field, int value) { old.Add(new KeyValuePair<int, int>(field, v.ReadInt32(entryBase + 4 * field))); v.WriteInt32(entryBase + 4 * field, value); }
                foreach (var kv in values) Put(gpu.Control(kv.Key).Field, kv.Value);
                if (settings.Fan is int speed)
                {
                    var auto = v.ReadInt32(entryBase + 4 * MacmLayout.FanFlags);
                    if (speed != GpuSettings.AutoFan) Put(MacmLayout.FanSpeed, speed);
                    Put(MacmLayout.FanFlags, speed == GpuSettings.AutoFan ? auto | MacmLayout.FanAuto : auto & ~MacmLayout.FanAuto);
                }
                if (curve != null && gpu.HasCurve)
                {
                    for (var i = 0; i < gpu.Curve.Count; i++) Put(MacmLayout.CurvePoints + 3 * i + 2, curve.Length == 0 ? 0 : curve[i]);
                    Put(MacmLayout.CurveLock, 0);
                    Put(0, curve.Length == 0 ? gpu.Flags & ~MacmLayout.FlagCurveOn : gpu.Flags | MacmLayout.FlagCurveOn);
                }
                v.WriteInt32(MacmLayout.OffCommand, MacmLayout.FlushCommand);

                for (var waited = 0; v.ReadInt32(MacmLayout.OffCommand) != 0; waited += PollMs)
                {
                    if (waited >= timeout.TotalMilliseconds)
                    {
                        // Put the old values back; Command stays FLUSH so a late flush applies the originals, not the overclock.
                        foreach (var kv in old) v.WriteInt32(entryBase + 4 * kv.Key, kv.Value);
                        // Command already 0: Afterburner took the flush before the rollback, so flush again to make it apply the old values.
                        var late = v.ReadInt32(MacmLayout.OffCommand) == 0;
                        if (late) v.WriteInt32(MacmLayout.OffCommand, MacmLayout.FlushCommand);
                        return Done(gpuIndex, gpu, values, null, MacmApplyResult.Timeout, late
                            ? "Afterburner applied the change before the rollback; old values written back and flushed again"
                            : "Afterburner did not take the command; old values written back, flush left pending");
                    }
                    _sleep(PollMs);
                }
                return quiet ? MacmApplyResult.Applied : Done(gpuIndex, gpu, values, Parse(v), MacmApplyResult.Applied, null, (curve == null ? "" : curve.Length == 0 ? "curve off " : "curve of " + curve.Length + " points ") + (settings.Fan == null ? "" : "fan " + (settings.Fan == GpuSettings.AutoFan ? "auto" : settings.Fan + " %")));
            }
        }

        MacmApplyResult Done(int index, MacmGpu before, IDictionary<string, int> values, MacmSnapshot after, MacmApplyResult r, string why, string more = "")
        {
            var gpu = before != null ? before.GpuId : "GPU" + index;
            var changes = values == null ? "" : string.Join(", ", values.Select(kv =>
            {
                var old = before?.Control(kv.Key);
                var now = after?.Gpus.FirstOrDefault(g => g.Index == index)?.Control(kv.Key);
                return kv.Key + " " + (old != null && old.Available ? old.Value.ToString() : "?") + " -> " + kv.Value
                    + (now != null ? " (read back " + now.Value + ")" : "");
            }));
            try { _log("macm | apply | gpu " + gpu + " | " + changes + (more == "" ? "" : (changes == "" ? "" : ", ") + more.Trim()) + " | " + r + (why != null ? " | " + why : "")); } catch { }
            return r;
        }
    }
}
