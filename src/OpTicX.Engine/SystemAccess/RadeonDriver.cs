using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace OpTicX.Engine.SystemAccess
{
    /// <summary>What the Radeon driver says about its card. A setting that is not in Values is one this card or driver does not have.</summary>
    public class RadeonState
    {
        public string Name;
        public IReadOnlyDictionary<string, int> Values = new Dictionary<string, int>();
        public int MinFps, MaxFps; // what the frame limit accepts; 0 = unknown
    }

    /// <summary>The AMD driver's own settings, the ones AMD Software shows under «Gaming, Graphics».</summary>
    public interface IRadeonDriver
    {
        bool Available { get; }
        RadeonState Read();
        /// <summary>In the order given. One the driver refuses is skipped: reading again tells.</summary>
        void Set(IEnumerable<KeyValuePair<string, int>> values);
        void ClearShaders();
    }

    /// <summary>
    /// AMD's public interface (ADLX), shipped with the driver. Nothing is installed.
    /// The position of each call is the one in AMD's headers (SDK/Include/ISystem.h and I3DSettings*.h).
    /// </summary>
    public class RadeonDriver : IRadeonDriver
    {
        // Settings that are only on or off: where the service hands them out, and which call turns them. 14 and 17 are for the whole PC, not per card.
        class Switch { public string Name; public int Service, Set; public bool Global; }
        static readonly Switch[] Switches =
        {
            new Switch { Name = "antilag", Service = 3, Set = 5 }, new Switch { Name = "chill", Service = 4, Set = 8 }, new Switch { Name = "boost", Service = 5, Set = 7 },
            new Switch { Name = "sharpen", Service = 6, Set = 7 }, new Switch { Name = "esync", Service = 7, Set = 5 }, new Switch { Name = "mlaa", Service = 11, Set = 5 },
            new Switch { Name = "rsr", Service = 14, Set = 5, Global = true }, new Switch { Name = "frames", Service = 17, Set = 5, Global = true },
        };
        const int VSync = 8, Limit = 9, Aniso = 12, Tess = 13, Shaders = 15;
        const ulong Known = 2UL << 48 | 125; // the version of the headers this was written from: 2.0.0.125
        /// <summary>Tessellation levels are told apart from its two modes by this.</summary>
        public const int TessLevel = 100;

        readonly object gate = new object();
        readonly Func<string, IntPtr> entry;
        public RadeonDriver() : this(null) { }
        /// <summary>entry: the address of one of the library's functions. Replaced by tests.</summary>
        public RadeonDriver(Func<string, IntPtr> entry) { this.entry = entry ?? Entry; }

        public bool Available => IntPtr.Size == 8 && entry("ADLXInitialize2") != IntPtr.Zero | entry("ADLXInitialize") != IntPtr.Zero;

        public RadeonState Read()
        {
            var state = new RadeonState(); var v = new Dictionary<string, int>();
            Session((services, more, gpu, name) =>
            {
                state.Name = name;
                foreach (var s in Switches) With(services, more, gpu, s.Service, s.Global, f => { if (Flag(f, 4, out var on)) v[s.Name] = on ? 1 : 0; });
                With(services, more, gpu, VSync, false, f => { if (Number(f, 5, out var m)) v["vsync"] = m; });
                With(services, more, gpu, Limit, false, f =>
                {
                    if (!Flag(f, 4, out var on) || !Number(f, 6, out var fps)) return;
                    v["limit"] = on ? fps : 0;
                    if (Fn<RangeFn>(f, 5)(f, out var r) == 0) { state.MinFps = r.Min; state.MaxFps = r.Max; }
                });
                With(services, more, gpu, Aniso, false, f => { if (Flag(f, 4, out var on) && Number(f, 5, out var level)) v["aniso"] = on ? level : 0; });
                With(services, more, gpu, Tess, false, f => { if (Number(f, 4, out var mode) && Number(f, 5, out var level)) v["tess"] = mode == 2 ? TessLevel + level : mode; });
            });
            state.Values = v;
            return state;
        }

        public void Set(IEnumerable<KeyValuePair<string, int>> values)
        {
            var all = values.ToList();
            Session((services, more, gpu, _) =>
            {
                foreach (var s in all)
                {
                    int on = s.Value > 0 ? 1 : 0, value = s.Value;
                    var w = Switches.FirstOrDefault(x => x.Name == s.Key);
                    if (w != null) With(services, more, gpu, w.Service, w.Global, f => Fn<SetFlag>(f, w.Set)(f, (byte)on));
                    else if (s.Key == "vsync") With(services, more, gpu, VSync, false, f => Fn<SetNumber>(f, 6)(f, value));
                    else if (s.Key == "limit") With(services, more, gpu, Limit, false, f => { Fn<SetFlag>(f, 7)(f, (byte)on); if (on == 1) Fn<SetNumber>(f, 8)(f, value); });
                    else if (s.Key == "aniso") With(services, more, gpu, Aniso, false, f => { Fn<SetFlag>(f, 6)(f, (byte)on); if (on == 1) Fn<SetNumber>(f, 7)(f, value); });
                    else if (s.Key == "tess") With(services, more, gpu, Tess, false, f => { Fn<SetNumber>(f, 6)(f, value >= TessLevel ? 2 : value); if (value >= TessLevel) Fn<SetNumber>(f, 7)(f, value - TessLevel); });
                    else throw new ArgumentException("unknown Radeon setting " + s.Key);
                }
            });
        }

        public void ClearShaders()
        {
            var done = false;
            Session((services, more, gpu, _) => With(services, more, gpu, Shaders, false, f => done = Ok(Fn<Plain>(f, 4)(f))));
            if (!done) throw new InvalidOperationException("AMD driver: the shader cache could not be cleared");
        }

        // One setting's own object, only if this card has it; always let go afterwards.
        static void With(IntPtr services, IntPtr more, IntPtr gpu, int service, bool global, Action<IntPtr> work)
        {
            var from = service > 16 ? more : services; // the newer half of the service: an older driver does not have it
            if (from == IntPtr.Zero) return;
            IntPtr f;
            var r = global ? Fn<OutFn>(from, service)(from, out f) : Fn<GpuFn>(from, service)(from, gpu, out f);
            if (!Ok(r) || f == IntPtr.Zero) return;
            try { if (Flag(f, 3, out var has) && has) work(f); }
            finally { Free(f); }
        }

        void Session(Action<IntPtr, IntPtr, IntPtr, string> work)
        {
            if (!Available) throw new InvalidOperationException("no AMD driver");
            lock (gate)
            {
                // Never asks an older library for more than it has.
                var version = Known;
                var ask = entry("ADLXQueryFullVersion");
                if (ask != IntPtr.Zero && Marshal.GetDelegateForFunctionPointer<VersionFn>(ask)(out var has) == 0 && has < version) version = has;
                var second = entry("ADLXInitialize2");
                var system = IntPtr.Zero;
                Check(second != IntPtr.Zero ? Marshal.GetDelegateForFunctionPointer<Init2>(second)(version, out system, out _) : Marshal.GetDelegateForFunctionPointer<Init>(entry("ADLXInitialize"))(version, out system), "start");
                IntPtr cards = IntPtr.Zero, gpu = IntPtr.Zero, services = IntPtr.Zero, more = IntPtr.Zero;
                try
                {
                    Check(Fn<OutFn>(system, 1)(system, out cards), "cards");
                    gpu = Card(cards);
                    if (gpu == IntPtr.Zero) throw new InvalidOperationException("no AMD graphics card");
                    Check(Fn<OutFn>(system, 7)(system, out services), "settings");
                    if (!Ok(Fn<QueryFn>(services, 2)(services, "IADLX3DSettingsServices1", out more))) more = IntPtr.Zero;
                    work(services, more, gpu, Name(gpu));
                }
                finally
                {
                    Free(more); Free(services); Free(gpu); Free(cards); // the system object is the library's own
                    var end = entry("ADLXTerminate");
                    if (end != IntPtr.Zero) Marshal.GetDelegateForFunctionPointer<End>(end)();
                }
            }
        }

        // The card with its own memory; the one inside the processor only when it is alone.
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

        static string Name(IntPtr gpu) => Ok(Fn<OutFn>(gpu, 7)(gpu, out var text)) && text != IntPtr.Zero ? Marshal.PtrToStringAnsi(text) : "";
        static bool Flag(IntPtr o, int call, out bool on) { var ok = Ok(Fn<FlagFn>(o, call)(o, out var b)); on = b != 0; return ok; }
        static bool Number(IntPtr o, int call, out int v) => Ok(Fn<NumberFn>(o, call)(o, out v));
        static void Free(IntPtr o) { if (o != IntPtr.Zero) Fn<Plain>(o, 1)(o); }
        static bool Ok(int r) => r >= 0 && r <= 2; // done, already on, already started
        static void Check(int r, string what) { if (!Ok(r)) throw new InvalidOperationException("AMD driver: " + what + " failed (" + r + ")"); }
        static T Fn<T>(IntPtr o, int call) => Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(o), call * IntPtr.Size));

        static IntPtr Entry(string name)
        {
            const uint System32 = 0x800;
            var lib = LoadLibraryEx("amdadlx64.dll", IntPtr.Zero, System32);
            return lib == IntPtr.Zero ? IntPtr.Zero : GetProcAddress(lib, name);
        }

        [StructLayout(LayoutKind.Sequential)] internal struct Range { public int Min, Max, Step; }
        internal delegate int VersionFn(out ulong version);
        internal delegate int Init(ulong version, out IntPtr system);
        internal delegate int Init2(ulong version, out IntPtr system, out IntPtr mapping);
        internal delegate int End();
        internal delegate int Plain(IntPtr self);
        internal delegate uint CountFn(IntPtr self);
        internal delegate int AtFn(IntPtr self, uint index, out IntPtr item);
        internal delegate int OutFn(IntPtr self, out IntPtr item);
        internal delegate int GpuFn(IntPtr self, IntPtr gpu, out IntPtr item);
        internal delegate int QueryFn(IntPtr self, [MarshalAs(UnmanagedType.LPWStr)] string id, out IntPtr item);
        internal delegate int FlagFn(IntPtr self, out byte on);
        internal delegate int SetFlag(IntPtr self, byte on);
        internal delegate int NumberFn(IntPtr self, out int value);
        internal delegate int SetNumber(IntPtr self, int value);
        internal delegate int RangeFn(IntPtr self, out Range range);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibraryEx(string file, IntPtr zero, uint flags);
        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, ExactSpelling = true)] static extern IntPtr GetProcAddress(IntPtr lib, string name);
    }
}
