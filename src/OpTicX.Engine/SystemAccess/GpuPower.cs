using System;
using System.Runtime.InteropServices;

namespace OpTicX.Engine.SystemAccess
{
    /// <summary>A graphics card's power limit, read and set through the maker's driver. Everything is a percentage; Default is the factory value (about 100 on NVIDIA, 0 on AMD). A value is always kept inside Min..Max, so the card is never pushed past what it itself allows.</summary>
    public class GpuPowerRange
    {
        public string Name = "";
        public int Current, Min, Max, Default;
        public bool Ok => Max > Min && Current >= Min && Current <= Max;
    }

    /// <summary>One graphics card's power limit, through the NVIDIA or AMD driver. Null range = the card or driver does not expose it. Setting is clamped to the card's range; it never raises the temperature limit and never touches firmware, so it is reversible.</summary>
    public interface IGpuPower
    {
        bool Available { get; }
        string Vendor { get; } // "nvidia" | "amd"
        GpuPowerRange Read();          // null when not supported
        void Set(int percent);         // clamped to Min..Max
    }

    /// <summary>Picks the card OpTicX can tune: NVIDIA first, then AMD. Null = neither exposes a power limit here.</summary>
    public static class GpuPower
    {
        public static IGpuPower Detect(Func<IGpuPower> nvidia = null, Func<IGpuPower> amd = null)
        {
            var nv = (nvidia ?? (() => new NvidiaPower()))();
            if (nv != null && nv.Available) return nv;
            var rad = (amd ?? (() => new RadeonPower()))();
            return rad != null && rad.Available ? rad : null;
        }

        /// <summary>The choices a page offers inside a card's range: the factory value, and steps of `step` each way, all clamped and in order.</summary>
        public static System.Collections.Generic.IReadOnlyList<int> Choices(GpuPowerRange r, int step)
        {
            var set = new System.Collections.Generic.SortedSet<int> { r.Default, r.Min, r.Max, r.Current };
            for (var v = r.Default; v <= r.Max; v += step) set.Add(v);
            for (var v = r.Default; v >= r.Min; v -= step) set.Add(v);
            var list = new System.Collections.Generic.List<int>();
            foreach (var v in set) if (v >= r.Min && v <= r.Max) list.Add(v);
            return list;
        }
    }

    /// <summary>NVIDIA's power limit through NvAPI's private calls: not documented by NVIDIA, layout taken from open projects (NvAPIWrapper, nvapi-rs) and not yet tried on a real card. The power value NvAPI uses is per-mille of the factory limit, so 100% is 100000. Read before any write: a driver whose layout does not match is left untouched.</summary>
    public class NvidiaPower : IGpuPower
    {
        // NvAPI function ids (public, long documented in open reverse-engineering projects; the same style as NvidiaDriver's own ids).
        const uint Init = 0x0150E828, Enum = 0xE5AC921F, GetInfo = 0x34206D86, GetStatus = 0x70916171, SetStatus = 0xAD95F5ED;
        // MAKE_NVAPI_VERSION(struct, 1) = sizeof | (1<<16). Status is 72 bytes, Info is 184.
        const int StatusVer = 72 | 1 << 16, InfoVer = 184 | 1 << 16;
        // From the start of each struct: an 8-byte header, then entry[0].
        const int InfoValid = 4, InfoCount = 5, InfoMin = 8 + 12, InfoDef = 8 + 24, InfoMax = 8 + 36;
        const int StatusCount = 4, StatusPower = 8 + 8;

        readonly object gate = new object();
        readonly Func<uint, IntPtr> query;
        bool? ready;

        public NvidiaPower() : this(null) { }
        /// <summary>query: resolves an NvAPI function id to its address. Replaced by tests.</summary>
        public NvidiaPower(Func<uint, IntPtr> query) { this.query = query ?? QueryInterface; }

        public string Vendor => "nvidia";

        public bool Available
        {
            get
            {
                lock (gate)
                {
                    if (ready == null)
                        try { ready = IntPtr.Size == 8 && Fn<Plain>(Init)() == 0 && Read() != null; }
                        catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException || e is InvalidOperationException) { ready = false; }
                    return ready.Value;
                }
            }
        }

        public GpuPowerRange Read()
        {
            lock (gate)
            {
                var gpu = First();
                if (gpu == IntPtr.Zero) return null;
                int min, def, max, cur;
                var info = Marshal.AllocHGlobal(184);
                var status = Marshal.AllocHGlobal(72);
                try
                {
                    Zero(info, 184); Marshal.WriteInt32(info, InfoVer);
                    if (Fn<GpuBuf>(GetInfo)(gpu, info) != 0) return null;
                    if (Marshal.ReadByte(info, InfoValid) == 0 || Marshal.ReadByte(info, InfoCount) == 0) return null;
                    min = (Marshal.ReadInt32(info, InfoMin) + 999) / 1000; def = PerCent(Marshal.ReadInt32(info, InfoDef)); max = PerCent(Marshal.ReadInt32(info, InfoMax));
                    Zero(status, 72); Marshal.WriteInt32(status, StatusVer);
                    if (Fn<GpuBuf>(GetStatus)(gpu, status) != 0 || Marshal.ReadInt32(status, StatusCount) < 1) return null;
                    cur = PerCent(Marshal.ReadInt32(status, StatusPower));
                }
                finally { Marshal.FreeHGlobal(info); Marshal.FreeHGlobal(status); }
                // A layout that does not match reads back nonsense: refuse rather than write to it.
                if (def < 50 || def > 150 || min <= 0 || max < def || min > def || cur < min || cur > max) return null;
                return new GpuPowerRange { Name = "NVIDIA", Min = min, Max = max, Default = def, Current = cur };
            }
        }

        public void Set(int percent)
        {
            lock (gate)
            {
                var r = Read();
                if (r == null) throw new InvalidOperationException("this NVIDIA card does not expose a power limit");
                var value = Math.Max(r.Min, Math.Min(r.Max, percent)) * 1000; // back to per-mille
                var gpu = First();
                var status = Marshal.AllocHGlobal(72);
                try
                {
                    Zero(status, 72); Marshal.WriteInt32(status, StatusVer);
                    // What the driver has now, with only the power value changed.
                    if (Fn<GpuBuf>(GetStatus)(gpu, status) != 0 || Marshal.ReadInt32(status, StatusCount) < 1) throw new InvalidOperationException("NVIDIA driver: the power limit could not be read");
                    Marshal.WriteInt32(status, StatusPower, value);
                    if (Fn<GpuBuf>(SetStatus)(gpu, status) != 0) throw new InvalidOperationException("NVIDIA driver refused the power limit");
                }
                finally { Marshal.FreeHGlobal(status); }
            }
        }

        static int PerCent(int perMille) => perMille / 1000;

        IntPtr First()
        {
            var handles = new IntPtr[64];
            if (Fn<EnumFn>(Enum)(handles, out var count) != 0 || count <= 0) return IntPtr.Zero;
            return handles[0];
        }

        static void Zero(IntPtr b, int size) => Marshal.Copy(new byte[size], 0, b, size);

        T Fn<T>(uint id)
        {
            var p = query(id);
            if (p == IntPtr.Zero) throw new InvalidOperationException("NVIDIA driver: call 0x" + id.ToString("x8") + " missing");
            return Marshal.GetDelegateForFunctionPointer<T>(p);
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Plain();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int EnumFn([Out] IntPtr[] handles, out int count);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int GpuBuf(IntPtr gpu, IntPtr buffer);
        [DllImport("nvapi64.dll", EntryPoint = "nvapi_QueryInterface", CallingConvention = CallingConvention.Cdecl), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern IntPtr QueryInterface(uint id);
    }

    /// <summary>AMD's power limit through ADLX (shipped with the driver; nothing is installed). ADLX gives the limit as a percentage and clamps it to the range it reports (IADLXManualPowerTuning, GetGPUTuningServices). Positions are the ones in AMD's headers (ISystem.h, IGPUTuning.h, IGPUManualPowerTuning.h).</summary>
    public class RadeonPower : IGpuPower
    {
        const ulong Known = 2UL << 48 | 125; // 2.0.0.125, as RadeonDriver
        readonly object gate = new object();
        readonly Func<string, IntPtr> entry;
        bool? ready;

        public RadeonPower() : this(null) { }
        public RadeonPower(Func<string, IntPtr> entry) { this.entry = entry ?? Entry; }

        public string Vendor => "amd";

        public bool Available
        {
            get
            {
                lock (gate)
                {
                    if (ready == null)
                        try { ready = IntPtr.Size == 8 && (entry("ADLXInitialize2") != IntPtr.Zero || entry("ADLXInitialize") != IntPtr.Zero) && Read() != null; }
                        catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException || e is InvalidOperationException) { ready = false; }
                    return ready.Value;
                }
            }
        }

        public GpuPowerRange Read()
        {
            GpuPowerRange result = null;
            Tuning((power, power1, name) =>
            {
                if (Fn<RangeFn>(power, 3)(power, out var range) != 0 || Fn<NumberFn>(power, 4)(power, out var cur) != 0) return;
                var def = 0;
                if (power1 != IntPtr.Zero) Fn<NumberFn>(power1, 10)(power1, out def); // IADLXManualPowerTuning1.GetPowerLimitDefault
                result = new GpuPowerRange { Name = name, Min = range.Min, Max = range.Max, Default = def, Current = Math.Max(range.Min, Math.Min(range.Max, cur)) };
            });
            return result != null && result.Max > result.Min ? result : null;
        }

        public void Set(int percent) => Tuning((power, power1, name) =>
        {
            if (Fn<RangeFn>(power, 3)(power, out var range) != 0) throw new InvalidOperationException("this AMD card does not expose a power limit");
            var value = Math.Max(range.Min, Math.Min(range.Max, percent));
            var r = Fn<SetNumberFn>(power, 5)(power, value); // SetPowerLimit
            if (r < 0 || r > 2) throw new InvalidOperationException("AMD driver refused the power limit (" + r + ")");
        });

        // Opens ADLX, finds the card and its manual power tuning object, and lets go of everything afterwards.
        void Tuning(Action<IntPtr, IntPtr, string> work)
        {
            lock (gate)
            {
                var version = Known;
                var ask = entry("ADLXQueryFullVersion");
                if (ask != IntPtr.Zero && Marshal.GetDelegateForFunctionPointer<VersionFn>(ask)(out var has) == 0 && has < version) version = has;
                var second = entry("ADLXInitialize2");
                IntPtr system = IntPtr.Zero;
                Check(second != IntPtr.Zero ? Marshal.GetDelegateForFunctionPointer<Init2>(second)(version, out system, out _) : Marshal.GetDelegateForFunctionPointer<Init>(entry("ADLXInitialize"))(version, out system), "start");
                IntPtr cards = IntPtr.Zero, gpu = IntPtr.Zero, tuning = IntPtr.Zero, power = IntPtr.Zero, power1 = IntPtr.Zero;
                try
                {
                    Check(Fn<OutFn>(system, 1)(system, out cards), "cards");       // ISystem.GetGPUs
                    gpu = Card(cards);
                    if (gpu == IntPtr.Zero) return;
                    Check(Fn<OutFn>(system, 8)(system, out tuning), "tuning");      // ISystem.GetGPUTuningServices
                    if (Fn<SupportedFn>(tuning, 11)(tuning, gpu, out var ok) != 0 || ok == 0) return; // IsSupportedManualPowerTuning
                    if (Fn<GpuFn>(tuning, 17)(tuning, gpu, out var iface) != 0 || iface == IntPtr.Zero) return; // GetManualPowerTuning
                    try
                    {
                        if (Fn<QueryFn>(iface, 2)(iface, "IADLXManualPowerTuning", out power) != 0 || power == IntPtr.Zero) return;
                        if (Fn<QueryFn>(iface, 2)(iface, "IADLXManualPowerTuning1", out power1) != 0) power1 = IntPtr.Zero;
                        work(power, power1, Name(gpu));
                    }
                    finally { Free(power1); Free(power); Free(iface); }
                }
                finally
                {
                    Free(tuning); Free(gpu); Free(cards);
                    var end = entry("ADLXTerminate");
                    if (end != IntPtr.Zero) Marshal.GetDelegateForFunctionPointer<End>(end)();
                }
            }
        }

        static IntPtr Card(IntPtr cards)
        {
            var best = IntPtr.Zero; var bestOwn = false;
            var n = Fn<CountFn>(cards, 3)(cards);
            for (uint i = 0; i < n; i++)
            {
                if (!Ok(Fn<AtFn>(cards, 11)(cards, i, out var g)) || g == IntPtr.Zero) continue;
                var own = Number(g, 5, out var type) && type == 2;
                if (best != IntPtr.Zero && (bestOwn || !own)) { Free(g); continue; }
                Free(best); best = g; bestOwn = own;
            }
            return best;
        }

        static string Name(IntPtr gpu) => Ok(Fn<OutFn>(gpu, 7)(gpu, out var text)) && text != IntPtr.Zero ? Marshal.PtrToStringAnsi(text) : "AMD Radeon";
        static bool Number(IntPtr o, int call, out int v) => Ok(Fn<NumberFn>(o, call)(o, out v));
        static void Free(IntPtr o) { if (o != IntPtr.Zero) Fn<Plain>(o, 1)(o); }
        static bool Ok(int r) => r >= 0 && r <= 2;
        static void Check(int r, string what) { if (!Ok(r)) throw new InvalidOperationException("AMD driver: " + what + " failed (" + r + ")"); }
        static T Fn<T>(IntPtr o, int call) => Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(o), call * IntPtr.Size));

        static IntPtr Entry(string name)
        {
            const uint System32 = 0x800;
            var lib = LoadLibraryEx("amdadlx64.dll", IntPtr.Zero, System32);
            return lib == IntPtr.Zero ? IntPtr.Zero : GetProcAddress(lib, name);
        }

        [StructLayout(LayoutKind.Sequential)] struct Range { public int Min, Max, Step; }
        delegate int VersionFn(out ulong version);
        delegate int Init(ulong version, out IntPtr system);
        delegate int Init2(ulong version, out IntPtr system, out IntPtr mapping);
        delegate int End();
        delegate int Plain(IntPtr self);
        delegate uint CountFn(IntPtr self);
        delegate int AtFn(IntPtr self, uint index, out IntPtr item);
        delegate int OutFn(IntPtr self, out IntPtr item);
        delegate int GpuFn(IntPtr self, IntPtr gpu, out IntPtr item);
        delegate int SupportedFn(IntPtr self, IntPtr gpu, out byte supported);
        delegate int QueryFn(IntPtr self, [MarshalAs(UnmanagedType.LPWStr)] string id, out IntPtr item);
        delegate int NumberFn(IntPtr self, out int value);
        delegate int SetNumberFn(IntPtr self, int value);
        delegate int RangeFn(IntPtr self, out Range range);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibraryEx(string file, IntPtr zero, uint flags);
        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, ExactSpelling = true)] static extern IntPtr GetProcAddress(IntPtr lib, string name);
    }
}
