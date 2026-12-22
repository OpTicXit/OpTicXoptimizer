using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace OpTicX.Engine.SystemAccess
{
    /// <summary>The NVIDIA driver's own settings, the ones its Control Panel shows under «Global settings».</summary>
    public interface INvidiaDriver
    {
        bool Available { get; }
        /// <summary>The value the user (or OpTicX) set; null = the driver's own default.</summary>
        uint? Get(uint id);
        /// <summary>Null goes back to the driver's default.</summary>
        void Set(uint id, uint? value);
    }

    /// <summary>NVIDIA's public interface (NvAPI, driver settings), shipped with the driver. Nothing is installed.</summary>
    public class NvidiaDriver : INvidiaDriver
    {
        const int NotFound = -160, Size = 12320, Version = Size | 1 << 16; // NVDRS_SETTING_V1
        const int AtId = 4100, AtType = 4104, AtPredefined = 4112, AtValue = 8220;
        readonly object gate = new object();
        bool? ready;

        public bool Available
        {
            get
            {
                lock (gate)
                {
                    if (ready == null) try { ready = IntPtr.Size == 8 && Fn<Plain>(0x0150e828)() == 0; } catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException || e is InvalidOperationException) { ready = false; }
                    return ready.Value;
                }
            }
        }

        // Opening a session loads every driver profile (about 0.2 s), so one session reads all the settings OpTicX knows and serves the reads that follow.
        static readonly TimeSpan Fresh = TimeSpan.FromSeconds(3);
        readonly Dictionary<uint, uint?> known = new Dictionary<uint, uint?>();
        DateTime knownAt;

        public uint? Get(uint id)
        {
            lock (gate)
            {
                if (DateTime.UtcNow - knownAt < Fresh && known.TryGetValue(id, out var k)) return k;
                known.Clear();
                uint? v = null;
                Session((s, p) =>
                {
                    v = Read(s, p, id);
                    foreach (var other in Changes.NvidiaSettingChange.Ids.Values)
                        try { known[other] = Read(s, p, other); } catch (InvalidOperationException) { } // its own Get reports it
                });
                knownAt = DateTime.UtcNow;
                return v;
            }
        }

        public void Set(uint id, uint? value) => Session((s, p) =>
        {
            var fresh = value != null && DateTime.UtcNow - knownAt < Fresh && known.Count > 0;
            if (!fresh) known.Clear();
            Write(s, p, id, value);
            Check(Fn<One>(0xfcbc7e14)(s), "save");
            if (fresh) { known[id] = Read(s, p, id); knownAt = DateTime.UtcNow; }
        });

        /// <summary>Writes and reads back in a session that is thrown away: proves the calls work and leaves the driver as it was.</summary>
        public uint? Rehearse(uint id, uint? value) { uint? v = null; Session((s, p) => { Write(s, p, id, value); v = Read(s, p, id); }); return v; }

        static uint? Read(IntPtr s, IntPtr profile, uint id)
        {
            var b = Marshal.AllocHGlobal(Size);
            try
            {
                Clear(b);
                var r = Fn<GetFn>(0x73bf8338)(s, profile, id, b);
                if (r == NotFound) return null;
                Check(r, "read");
                return Marshal.ReadInt32(b, AtPredefined) != 0 ? (uint?)null : unchecked((uint)Marshal.ReadInt32(b, AtValue));
            }
            finally { Marshal.FreeHGlobal(b); }
        }

        static void Write(IntPtr s, IntPtr profile, uint id, uint? value)
        {
            if (value == null)
            {
                if (Read(s, profile, id) == null) return;
                // A setting NVIDIA ships a value for goes back to it; any other one is removed.
                if (Fn<IdFn>(0x53f0381e)(s, profile, id) != 0 || Read(s, profile, id) != null) Check(Fn<IdFn>(0xe4a26362)(s, profile, id), "reset");
                return;
            }
            var b = Marshal.AllocHGlobal(Size);
            try
            {
                Clear(b);
                Marshal.WriteInt32(b, AtId, unchecked((int)id)); Marshal.WriteInt32(b, AtType, 0); Marshal.WriteInt32(b, AtValue, unchecked((int)value.Value));
                Check(Fn<SetFn>(0x577dd202)(s, profile, b), "write");
            }
            finally { Marshal.FreeHGlobal(b); }
        }

        static void Clear(IntPtr b) { Marshal.Copy(new byte[Size], 0, b, Size); Marshal.WriteInt32(b, Version); }

        void Session(Action<IntPtr, IntPtr> work)
        {
            if (!Available) throw new InvalidOperationException("no NVIDIA driver");
            lock (gate)
            {
                Check(Fn<OutFn>(0x0694d52e)(out var s), "session");
                try
                {
                    Check(Fn<One>(0x375dbd6b)(s), "load");
                    Check(Fn<ProfileFn>(0x617bff9f)(s, out var p), "profile");
                    work(s, p);
                }
                finally { Fn<One>(0xdad9cff8)(s); }
            }
        }

        static void Check(int r, string what) { if (r != 0) throw new InvalidOperationException("NVIDIA driver: " + what + " failed (" + r + ")"); }

        static T Fn<T>(uint id)
        {
            var p = QueryInterface(id);
            if (p == IntPtr.Zero) throw new InvalidOperationException("NVIDIA driver: call 0x" + id.ToString("x8") + " missing");
            return Marshal.GetDelegateForFunctionPointer<T>(p);
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Plain();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int One(IntPtr session);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int OutFn(out IntPtr session);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int ProfileFn(IntPtr session, out IntPtr profile);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int GetFn(IntPtr session, IntPtr profile, uint id, IntPtr setting);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int SetFn(IntPtr session, IntPtr profile, IntPtr setting);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int IdFn(IntPtr session, IntPtr profile, uint id);
        [DllImport("nvapi64.dll", EntryPoint = "nvapi_QueryInterface", CallingConvention = CallingConvention.Cdecl), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern IntPtr QueryInterface(uint id);
    }
}
