using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading;

namespace OpTicX.Engine.SystemAccess
{
    /// <summary>One live recording of Windows' own events (event tracing, ETW). Needs administrator. The callback gets an EVENT_RECORD, 64-bit layout.</summary>
    public class EtwSession
    {
        const uint RealTime = 0x100, SystemLogger = 0x02000000, EventRecords = 0x10000000, RawTime = 0x1000, StopSession = 1, FilterByEventId = 0x80000200;
        const int PropertiesSize = 120, LogFileSize = 448; // 64-bit sizes of EVENT_TRACE_PROPERTIES and EVENT_TRACE_LOGFILEW

        delegate void RecordCallback(IntPtr record);
        readonly string name;
        readonly uint kernelFlags;
        RecordCallback callback; // kept here: Windows calls it for as long as the recording lasts
        Thread reader;
        ulong session, consumer;
        int failed; // records our own code could not read

        /// <summary>kernelFlags: EVENT_TRACE_FLAG_* for the kernel's own events; their time stamps stay in performance counter ticks. 0 = normal providers, in 100 ns.</summary>
        public EtwSession(string name, uint kernelFlags = 0) { this.name = name; this.kernelFlags = kernelFlags; }

        public void Start(Action<IntPtr> onRecord, Action enable = null)
        {
            if (!Environment.Is64BitProcess) throw new PlatformNotSupportedException();
            Control(); // one left over from a run that was killed
            var p = Properties();
            // A kernel session needs an identity of its own.
            if (kernelFlags != 0) Marshal.Copy(Guid.NewGuid().ToByteArray(), 0, p + 24, 16);
            try { Check(StartTrace(out session, name, p)); }
            finally { Marshal.FreeHGlobal(p); }
            try { enable?.Invoke(); Open(onRecord); }
            catch { Control(); throw; }
        }

        /// <summary>Ends the recording once every pending event has been delivered. Returns how many Windows dropped.</summary>
        public int Stop()
        {
            if (reader == null) return 0; // never started, or stopped already
            var lost = Control(); // ends ProcessTrace too, after the last buffer
            if (lost < 0) lost = 1; // another program ended it before us: the recording is not whole
            if (!reader.Join(10000)) lost++; // still delivering: same
            lost += failed;
            CloseTrace(consumer);
            reader = null;
            return lost;
        }

        void Open(Action<IntPtr> onRecord)
        {
            failed = 0;
            // Windows calls this from native code: an exception leaving it would close the app.
            callback = r => { try { onRecord(r); } catch (Exception) { failed++; } };
            IntPtr text = Marshal.StringToHGlobalUni(name), log = Zeroed(LogFileSize);
            try
            {
                Marshal.WriteIntPtr(log, 8, text);
                Marshal.WriteInt32(log, 28, unchecked((int)(RealTime | EventRecords | (kernelFlags != 0 ? RawTime : 0))));
                Marshal.WriteIntPtr(log, 424, Marshal.GetFunctionPointerForDelegate(callback));
                consumer = OpenTrace(log);
                if (consumer == ulong.MaxValue) throw new Win32Exception(Marshal.GetLastWin32Error());
            }
            finally { Marshal.FreeHGlobal(log); Marshal.FreeHGlobal(text); }
            var handle = consumer;
            reader = new Thread(() => ProcessTrace(new[] { handle }, 1, IntPtr.Zero, IntPtr.Zero)) { IsBackground = true, Name = name };
            reader.Start();
        }

        /// <summary>Turns a provider on for a single event: some are very busy.</summary>
        public void Enable(Guid provider, ulong keywords, ushort eventId)
        {
            IntPtr ids = Marshal.AllocHGlobal(6), filter = Marshal.AllocHGlobal(16);
            try
            {
                Marshal.WriteByte(ids, 0, 1); Marshal.WriteByte(ids, 1, 0); Marshal.WriteInt16(ids, 2, 1); Marshal.WriteInt16(ids, 4, (short)eventId);
                Marshal.WriteInt64(filter, 0, ids.ToInt64()); Marshal.WriteInt32(filter, 8, 6); Marshal.WriteInt32(filter, 12, unchecked((int)FilterByEventId));
                var parameters = new EnableParameters { Version = 2, Filters = filter, FilterCount = 1 };
                Check(EnableTraceEx2(session, ref provider, 1, 5, keywords, 0, 0, ref parameters));
            }
            finally { Marshal.FreeHGlobal(filter); Marshal.FreeHGlobal(ids); }
        }

        // Stops the session by name; returns the events and buffers it lost, or -1 when it was not running.
        int Control()
        {
            var p = Properties();
            try { return ControlTrace(0, name, p, StopSession) == 0 ? Marshal.ReadInt32(p, 88) + Marshal.ReadInt32(p, 100) : -1; }
            finally { Marshal.FreeHGlobal(p); }
        }

        IntPtr Properties()
        {
            var size = PropertiesSize + 2 * 2 * 260;
            var p = Zeroed(size);
            Marshal.WriteInt32(p, 0, size);
            Marshal.WriteInt32(p, 40, 1);       // clock: performance counter
            Marshal.WriteInt32(p, 44, 0x20000); // WNODE_FLAG_TRACED_GUID
            Marshal.WriteInt32(p, 48, 64);      // KB per buffer
            Marshal.WriteInt32(p, 52, 16);
            Marshal.WriteInt32(p, 56, 256);
            Marshal.WriteInt32(p, 64, (int)(RealTime | (kernelFlags != 0 ? SystemLogger : 0)));
            Marshal.WriteInt32(p, 68, 1);       // flush every second
            Marshal.WriteInt32(p, 72, (int)kernelFlags);
            Marshal.WriteInt32(p, 112, PropertiesSize + 2 * 260);
            Marshal.WriteInt32(p, 116, PropertiesSize);
            return p;
        }

        static IntPtr Zeroed(int size) { var p = Marshal.AllocHGlobal(size); Marshal.Copy(new byte[size], 0, p, size); return p; }
        static void Check(uint error) { if (error != 0) throw new Win32Exception((int)error); }

        [StructLayout(LayoutKind.Sequential)]
        struct EnableParameters { public uint Version, EnableProperty, ControlFlags; public Guid SourceId; public IntPtr Filters; public uint FilterCount; }

        [DllImport("advapi32", CharSet = CharSet.Unicode, EntryPoint = "StartTraceW")] static extern uint StartTrace(out ulong handle, string name, IntPtr properties);
        [DllImport("advapi32", CharSet = CharSet.Unicode, EntryPoint = "ControlTraceW")] static extern uint ControlTrace(ulong handle, string name, IntPtr properties, uint code);
        [DllImport("advapi32")] static extern uint EnableTraceEx2(ulong handle, ref Guid provider, uint code, byte level, ulong any, ulong all, uint timeout, ref EnableParameters parameters);
        [DllImport("advapi32", SetLastError = true, EntryPoint = "OpenTraceW")] static extern ulong OpenTrace(IntPtr logFile);
        [DllImport("advapi32")] static extern uint ProcessTrace(ulong[] handles, uint count, IntPtr start, IntPtr end);
        [DllImport("advapi32")] static extern uint CloseTrace(ulong handle);
    }
}
