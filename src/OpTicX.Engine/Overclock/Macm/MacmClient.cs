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

    public class MacmGpu
    {
        public int Index;
        public string GpuId;
        public int Flags;
        public GpuControl CoreBoost, MemoryBoost, CoreClock, MemoryClock, PowerLimit, ThermalLimit;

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

    // GpuChanged: the GPU is gone or another GPU sits at its index now; nothing was written.
    public enum MacmApplyResult { Applied, Busy, Timeout, OutOfRange, NotAvailable, Incompatible, GpuChanged }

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
                });
            }
            return s;
        }

        // expectedGpuId: refuse when the entry at gpuIndex is another GPU (order changed since the caller read it).
        public MacmApplyResult Apply(int gpuIndex, IDictionary<string, int> values, TimeSpan timeout, string expectedGpuId = null)
        {
            IMacmView opened;
            try { opened = _open(); }
            catch (Exception e) { return Done(gpuIndex, null, values, null, MacmApplyResult.Incompatible, "cannot open Afterburner shared memory: " + e.Message); }
            using (var v = opened)
            {
                var snap = Parse(v);
                if (snap.State != MacmState.Ready) return Done(gpuIndex, null, values, null, MacmApplyResult.Incompatible, snap.Reason);
                var gpu = snap.Gpus.FirstOrDefault(g => g.Index == gpuIndex);
                if (gpu == null || values == null || values.Count == 0)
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

                var entryBase = v.ReadInt32(MacmLayout.OffHeaderSize) + gpuIndex * v.ReadInt32(MacmLayout.OffEntrySize);
                foreach (var kv in values) v.WriteInt32(entryBase + 4 * gpu.Control(kv.Key).Field, kv.Value);
                v.WriteInt32(MacmLayout.OffCommand, MacmLayout.FlushCommand);

                for (var waited = 0; v.ReadInt32(MacmLayout.OffCommand) != 0; waited += PollMs)
                {
                    if (waited >= timeout.TotalMilliseconds)
                    {
                        // Put the old values back; Command stays FLUSH so a late flush applies the originals, not the overclock.
                        foreach (var kv in values) v.WriteInt32(entryBase + 4 * gpu.Control(kv.Key).Field, gpu.Control(kv.Key).Value);
                        // Command already 0: Afterburner took the flush before the rollback, so flush again to make it apply the old values.
                        var late = v.ReadInt32(MacmLayout.OffCommand) == 0;
                        if (late) v.WriteInt32(MacmLayout.OffCommand, MacmLayout.FlushCommand);
                        return Done(gpuIndex, gpu, values, null, MacmApplyResult.Timeout, late
                            ? "Afterburner applied the change before the rollback; old values written back and flushed again"
                            : "Afterburner did not take the command; old values written back, flush left pending");
                    }
                    _sleep(PollMs);
                }
                return Done(gpuIndex, gpu, values, Parse(v), MacmApplyResult.Applied, null);
            }
        }

        MacmApplyResult Done(int index, MacmGpu before, IDictionary<string, int> values, MacmSnapshot after, MacmApplyResult r, string why)
        {
            var gpu = before != null ? before.GpuId : "GPU" + index;
            var changes = values == null ? "" : string.Join(", ", values.Select(kv =>
            {
                var old = before?.Control(kv.Key);
                var now = after?.Gpus.FirstOrDefault(g => g.Index == index)?.Control(kv.Key);
                return kv.Key + " " + (old != null && old.Available ? old.Value.ToString() : "?") + " -> " + kv.Value
                    + (now != null ? " (read back " + now.Value + ")" : "");
            }));
            try { _log("macm | apply | gpu " + gpu + " | " + changes + " | " + r + (why != null ? " | " + why : "")); } catch { }
            return r;
        }
    }
}
