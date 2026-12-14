using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace OpTicX.Engine.Overclock
{
    /// <summary>What one stretch of load gave: work done per second, and whether the card miscalculated or its driver went away.</summary>
    public class GpuRun { public double Core, Memory; public bool Error, Lost; public bool Bad => Error || Lost; }

    public interface IGpuBench
    {
        /// <summary>Loads the card for that long and compares every result with the ones taken at the starting clocks.</summary>
        GpuRun Run(TimeSpan time, Func<bool> stop);
        /// <summary>Opens the card again after its driver was reset.</summary>
        void Reopen();
    }

    /// <summary>Keeps one graphics card busy with Direct3D 11 compute work whose answers are known, so a wrong one shows the clocks are too high.
    /// Only what Windows ships (d3d11, dxgi, d3dcompiler_47); it never changes a setting.</summary>
    public class ComputeLoad : IGpuBench, IDisposable
    {
        const int Results = 65536, Uav = 0x80, Constant = 4, Structured = 0x40;
        const string Hlsl = @"
cbuffer C : register(b0) { uint loops; uint turn; uint2 pad; };
RWStructuredBuffer<uint> o : register(u0);
RWStructuredBuffer<uint4> s : register(u1);
RWStructuredBuffer<uint4> d : register(u2);
[numthreads(64,1,1)] void clear(uint3 id : SV_DispatchThreadID) { o[id.x] = 0; }
[numthreads(64,1,1)] void core(uint3 id : SV_DispatchThreadID) {
  uint x = id.x * 2654435761u + 1; float4 f = float4(id.x & 255, (id.x >> 8) & 255, 64, 128) * 0.0039;
  [loop] for (uint i = 0; i < loops; i++) { x ^= x << 13; x ^= x >> 17; x ^= x << 5; f = frac(f * 1.618 + f.yzwx * 0.37 + 0.11); f = sqrt(f * f.wxyz + 0.01); }
  o[id.x] = x ^ asuint(f.x) ^ (asuint(f.y) << 3) ^ (asuint(f.z) << 5) ^ (asuint(f.w) << 7);
}
[numthreads(256,1,1)] void fill(uint3 id : SV_DispatchThreadID) { for (uint k = 0; k < 4; k++) { uint i = id.x * 4 + k; s[i] = (i + uint4(1, 2, 3, 4)) * 2654435761u; } }
[numthreads(256,1,1)] void copy(uint3 id : SV_DispatchThreadID) { for (uint k = 0; k < 4; k++) { uint i = id.x * 4 + k; d[i] = s[i].yzwx ^ 0x5A5AA5A5u; } }
[numthreads(256,1,1)] void sum(uint3 id : SV_DispatchThreadID) { for (uint k = 0; k < 4; k++) { uint4 v = s[id.x * 4 + k]; InterlockedAdd(o[(id.x * 4 + k) & 65535], v.x ^ (v.y * 3) ^ (v.z * 5) ^ (v.w * 7)); } }
";
        readonly int _vendor, _deviceId;
        readonly bool _software;
        int _bytes;
        readonly List<IntPtr> _owned = new List<IntPtr>();
        readonly Dictionary<string, IntPtr> _shaders = new Dictionary<string, IntPtr>();
        IntPtr _dev, _ctx, _out, _outView, _a, _aView, _b, _bView, _constants, _read;
        uint _loops; int _passes;
        uint[] _coreRight, _memRight;

        /// <summary>The card with that PCI id («VEN_10DE&amp;DEV_25A2…»). Null = Windows' software device, for tests.</summary>
        public ComputeLoad(string gpuId, int memoryMb = 256)
        {
            _software = gpuId == null; _bytes = memoryMb << 20;
            if (!_software && (!Id(gpuId, "VEN_", out _vendor) || !Id(gpuId, "&DEV_", out _deviceId))) throw new InvalidOperationException("unknown graphics card id");
            try { Open(); Calibrate(); } catch { Close(); throw; }
        }

        static bool Id(string s, string key, out int v)
        {
            v = 0; var i = s.IndexOf(key, StringComparison.OrdinalIgnoreCase);
            return i >= 0 && s.Length >= i + key.Length + 4 && int.TryParse(s.Substring(i + key.Length, 4), System.Globalization.NumberStyles.HexNumber, null, out v);
        }

        public void Reopen() { Close(); Open(); }
        public void Dispose() => Close();

        // ---- the work

        sealed class Lost : Exception { }

        // Work long enough to be measured, short enough (a few tens of ms) not to freeze the screen. Fixed from here on: the answers depend on it.
        void Calibrate()
        {
            var w = new Stopwatch();
            double Time(Action a) { a(); w.Restart(); a(); return w.Elapsed.TotalMilliseconds; }
            for (_loops = 64; _loops < 1 << 17 && Time(() => Core()) < 15; _loops *= 2) { }
            for (_passes = 2; _passes < 64 && Time(() => Memory()) < 40; _passes *= 2) { }
            _coreRight = Core(); _memRight = Memory();
            if (!Same(Core(), _coreRight) || !Same(Memory(), _memRight)) throw new InvalidOperationException("the graphics card already miscalculates at its current clocks");
        }

        public GpuRun Run(TimeSpan time, Func<bool> stop)
        {
            var r = new GpuRun(); var all = Stopwatch.StartNew();
            double core = 0, mem = 0; int nc = 0, nm = 0; var w = new Stopwatch();
            try
            {
                do
                {
                    // In turns of about half a second, so both the chip and its memory stay hot.
                    for (var t = Stopwatch.StartNew(); t.ElapsedMilliseconds < 500; nc++) { w.Restart(); var v = Core(); core += w.Elapsed.TotalSeconds; if (!Same(v, _coreRight)) { r.Error = true; return r; } }
                    for (var t = Stopwatch.StartNew(); t.ElapsedMilliseconds < 500; nm++) { w.Restart(); var v = Memory(); mem += w.Elapsed.TotalSeconds; if (!Same(v, _memRight)) { r.Error = true; return r; } }
                } while (all.Elapsed < time && !(stop?.Invoke() ?? false));
            }
            catch (Lost) { r.Lost = true; return r; }
            r.Core = nc / core; r.Memory = nm / mem;
            return r;
        }

        static bool Same(uint[] a, uint[] b) { for (var i = 0; i < a.Length; i++) if (a[i] != b[i]) return false; return true; }

        uint[] Core()
        {
            Dispatch("core", Results / 64, _aView, _bView);
            return Read();
        }

        uint[] Memory()
        {
            var groups = _bytes / 16 / 4 / 256;
            Dispatch("clear", Results / 64, _aView, _bView);
            Dispatch("fill", groups, _aView, _bView);
            for (var i = 0; i < _passes; i += 2) { Dispatch("copy", groups, _aView, _bView); Dispatch("copy", groups, _bView, _aView); }
            Dispatch("sum", groups, _aView, _bView);
            return Read();
        }

        void Dispatch(string shader, int groups, IntPtr src, IntPtr dst)
        {
            Fn<UpdateFn>(_ctx, 48)(_ctx, _constants, 0, IntPtr.Zero, new[] { _loops, 0u, 0u, 0u }, 0, 0);
            Fn<SetFn>(_ctx, 71)(_ctx, 0, 1, new[] { _constants });
            Fn<SetUavFn>(_ctx, 68)(_ctx, 0, 3, new[] { _outView, src, dst }, null);
            Fn<SetShaderFn>(_ctx, 69)(_ctx, _shaders[shader], IntPtr.Zero, 0);
            Fn<DispatchFn>(_ctx, 41)(_ctx, (uint)groups, 1, 1);
        }

        uint[] Read()
        {
            Fn<CopyFn>(_ctx, 47)(_ctx, _read, _out);
            if (Fn<MapFn>(_ctx, 14)(_ctx, _read, 0, 1, 0, out var m) < 0) throw new Lost();
            var raw = new int[Results]; Marshal.Copy(m.Data, raw, 0, Results);
            Fn<UnmapFn>(_ctx, 15)(_ctx, _read, 0);
            if (Fn<ReasonFn>(_dev, 39)(_dev) < 0) throw new Lost();
            return (uint[])(object)raw;
        }

        // ---- opening the card

        void Open()
        {
            var adapter = IntPtr.Zero;
            if (!_software)
            {
                foreach (var a in Adapters())
                    if (adapter == IntPtr.Zero && a.Desc.VendorId == _vendor && a.Desc.DeviceId == _deviceId) adapter = a.Pointer; else Marshal.Release(a.Pointer);
                if (adapter == IntPtr.Zero) throw new InvalidOperationException("graphics card not found");
            }
            try { Check(D3D11CreateDevice(adapter, _software ? 5 : 0, IntPtr.Zero, 0, new[] { 0xb000 }, 1, 7, out _dev, out _, out _ctx), "device"); }
            finally { if (adapter != IntPtr.Zero) Marshal.Release(adapter); }
            foreach (var n in new[] { "clear", "core", "fill", "copy", "sum" }) _shaders[n] = Shader(n);
            _constants = Buffer(16, 0, Constant, 0, 0);
            _out = Buffer(Results * 4, 0, Uav, 4, 0); _outView = View(_out);
            _read = Buffer(Results * 4, 3, 0, 0, 0x20000);
            while (true)
            {
                try { _a = Buffer(_bytes, 0, Uav, 16, 0); _b = Buffer(_bytes, 0, Uav, 16, 0); break; }
                catch (InvalidOperationException) when (_bytes > 64 << 20 && _coreRight == null) { _bytes /= 2; } // little video memory
            }
            _aView = View(_a); _bView = View(_b);
        }

        internal struct Adapter { public IntPtr Pointer; public AdapterDesc Desc; }

        /// <summary>Every graphics card Windows lists. The caller releases each pointer.</summary>
        internal static List<Adapter> Adapters()
        {
            var list = new List<Adapter>();
            var iid = new Guid("7b7166ec-21c7-44ae-b21a-c9ae321ae369"); Check(CreateDXGIFactory(ref iid, out var factory), "dxgi");
            try
            {
                for (uint i = 0; Fn<EnumFn>(factory, 7)(factory, i, out var a) >= 0; i++)
                    if (Fn<DescFn>(a, 8)(a, out var d) >= 0) list.Add(new Adapter { Pointer = a, Desc = d }); else Marshal.Release(a);
            }
            finally { Marshal.Release(factory); }
            return list;
        }

        /// <summary>Uses the PC's RAM as its own memory: integrated graphics.</summary>
        internal static bool SharesMemory(IntPtr adapter)
        {
            if (D3D11CreateDevice(adapter, 0, IntPtr.Zero, 0, new[] { 0xb000 }, 1, 7, out var dev, out _, out var ctx) < 0) return false;
            var o = new int[8]; // D3D11_FEATURE_DATA_D3D11_OPTIONS2: the last one is UnifiedMemoryArchitecture
            try { return Fn<FeatureFn>(dev, 33)(dev, 14, o, 32) >= 0 && o[7] != 0; }
            finally { Marshal.Release(ctx); Marshal.Release(dev); }
        }

        IntPtr Shader(string entry)
        {
            var src = Encoding.ASCII.GetBytes(Hlsl);
            var hr = D3DCompile(src, (IntPtr)src.Length, null, IntPtr.Zero, IntPtr.Zero, entry, "cs_5_0", 1 << 15, 0, out var code, out var errors);
            if (errors != IntPtr.Zero)
            {
                var text = hr < 0 ? Marshal.PtrToStringAnsi(Fn<PtrFn>(errors, 3)(errors)) : null; Marshal.Release(errors);
                if (hr < 0) throw new InvalidOperationException("shader " + entry + ": " + text);
            }
            Check(hr, "shader");
            try { Check(Fn<ShaderFn>(_dev, 18)(_dev, Fn<PtrFn>(code, 3)(code), Fn<PtrFn>(code, 4)(code), IntPtr.Zero, out var s), "shader"); _owned.Add(s); return s; }
            finally { Marshal.Release(code); }
        }

        IntPtr Buffer(int bytes, int usage, int bind, int stride, int cpu)
        {
            var d = new BufferDesc { Bytes = bytes, Usage = usage, Bind = bind, Cpu = cpu, Misc = stride > 0 ? Structured : 0, Stride = stride };
            Check(Fn<BufferFn>(_dev, 3)(_dev, ref d, IntPtr.Zero, out var b), "buffer"); _owned.Add(b); return b;
        }

        IntPtr View(IntPtr b) { Check(Fn<ViewFn>(_dev, 8)(_dev, b, IntPtr.Zero, out var v), "view"); _owned.Add(v); return v; }

        static void Check(int hr, string what) { if (hr < 0) throw new InvalidOperationException("Direct3D " + what + " 0x" + hr.ToString("X8")); }

        void Close()
        {
            foreach (var p in _owned) if (p != IntPtr.Zero) Marshal.Release(p);
            _owned.Clear(); _shaders.Clear();
            if (_ctx != IntPtr.Zero) Marshal.Release(_ctx); if (_dev != IntPtr.Zero) Marshal.Release(_dev);
            _ctx = _dev = IntPtr.Zero;
        }

        // ---- COM by hand: the number is the method's place in the interface.

        static T Fn<T>(IntPtr o, int slot) => Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(o), slot * IntPtr.Size));

        [StructLayout(LayoutKind.Sequential)] struct BufferDesc { public int Bytes, Usage, Bind, Cpu, Misc, Stride; }
        [StructLayout(LayoutKind.Sequential)] struct Mapped { public IntPtr Data; public uint Row, Depth; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        internal struct AdapterDesc { [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Name; public int VendorId, DeviceId, SubSys, Revision; public UIntPtr Video, System, Shared; public long Luid; }

        delegate int EnumFn(IntPtr o, uint i, out IntPtr adapter);
        delegate int DescFn(IntPtr o, out AdapterDesc d);
        delegate int FeatureFn(IntPtr o, int feature, [In, Out] int[] data, int size);
        delegate IntPtr PtrFn(IntPtr o);
        delegate int ReasonFn(IntPtr o);
        delegate int ShaderFn(IntPtr o, IntPtr code, IntPtr size, IntPtr linkage, out IntPtr shader);
        delegate int BufferFn(IntPtr o, ref BufferDesc d, IntPtr data, out IntPtr b);
        delegate int ViewFn(IntPtr o, IntPtr resource, IntPtr desc, out IntPtr view);
        delegate void SetFn(IntPtr o, uint start, uint n, IntPtr[] items);
        delegate void SetUavFn(IntPtr o, uint start, uint n, IntPtr[] items, uint[] counts);
        delegate void SetShaderFn(IntPtr o, IntPtr shader, IntPtr classes, uint n);
        delegate void DispatchFn(IntPtr o, uint x, uint y, uint z);
        delegate void CopyFn(IntPtr o, IntPtr dst, IntPtr src);
        delegate int MapFn(IntPtr o, IntPtr r, uint sub, int type, uint flags, out Mapped m);
        delegate void UnmapFn(IntPtr o, IntPtr r, uint sub);
        delegate void UpdateFn(IntPtr o, IntPtr r, uint sub, IntPtr box, uint[] data, uint row, uint depth);

        [DllImport("dxgi.dll")] static extern int CreateDXGIFactory(ref Guid iid, out IntPtr factory);
        [DllImport("d3d11.dll")] static extern int D3D11CreateDevice(IntPtr adapter, int type, IntPtr module, uint flags, int[] levels, uint n, uint sdk, out IntPtr dev, out int level, out IntPtr ctx);
        [DllImport("d3dcompiler_47.dll", CharSet = CharSet.Ansi)] static extern int D3DCompile(byte[] src, IntPtr size, string name, IntPtr defines, IntPtr include, string entry, string target, uint f1, uint f2, out IntPtr code, out IntPtr errors);
    }
}
