using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading;

namespace OpTicX.Engine.SystemAccess
{
    /// <summary>Who told Windows about the frame: the game's DirectX runtime, or the graphics kernel (the only one that sees Vulkan and OpenGL).</summary>
    public enum FrameOrigin { Dxgi, D3D9, Kernel }

    /// <summary>One frame handed to Windows. Ticks = 100 ns.</summary>
    public struct FrameEvent { public int Pid; public FrameOrigin Origin; public long Chain; public long Ticks; }

    public interface IFrameTrace
    {
        void Start(Action<FrameEvent> onFrame);
        /// <summary>Ends the recording once every pending event has been delivered. Returns how many Windows dropped.</summary>
        int Stop();
    }

    /// <summary>
    /// Listens to the present events Windows already publishes (event tracing, ETW). Nothing is loaded into the game and its memory is not read.
    /// Needs administrator.
    /// </summary>
    public class FrameTrace : IFrameTrace
    {
        const string Session = "OpTicX-Frames";
        const uint RealTime = 0x100, EventRecords = 0x10000000, StopSession = 1, FilterByEventId = 0x80000200;
        const int PropertiesSize = 120, LogFileSize = 448; // 64-bit sizes of EVENT_TRACE_PROPERTIES and EVENT_TRACE_LOGFILEW

        static readonly Guid Dxgi = new Guid("ca11c036-0102-4a2d-a6ad-f03cfed5d3c9"), D3D9 = new Guid("783aca0a-790e-4d7f-8451-aa850511c6b9"), Kernel = new Guid("802ec45a-1e99-4b83-9920-87c98277ba9d");
        // Present start in both runtimes, present info in the kernel.
        const ushort DxgiPresent = 42, D3D9Present = 1, KernelPresent = 184;

        delegate void RecordCallback(IntPtr record);
        RecordCallback callback; // kept here: Windows calls it for as long as the recording lasts
        Thread reader;
        ulong session, consumer;

        public void Start(Action<FrameEvent> onFrame)
        {
            if (!Environment.Is64BitProcess) throw new PlatformNotSupportedException();
            Control(); // one left over from a run that was killed
            var p = Properties();
            try { Check(StartTrace(out session, Session, p)); }
            finally { Marshal.FreeHGlobal(p); }
            try
            {
                Enable(Dxgi, 0x2, DxgiPresent);
                Enable(D3D9, 0x2, D3D9Present);
                Enable(Kernel, 0x8000001, KernelPresent);
                Open(onFrame);
            }
            catch { Control(); throw; }
        }

        public int Stop()
        {
            var lost = Control(); // ends ProcessTrace too, after the last buffer
            if (reader != null && !reader.Join(10000)) lost++; // still delivering: the recording is not whole
            CloseTrace(consumer);
            reader = null;
            return lost;
        }

        void Open(Action<FrameEvent> onFrame)
        {
            callback = r => { if (Parse(r, out var f)) onFrame(f); };
            IntPtr name = Marshal.StringToHGlobalUni(Session), log = Zeroed(LogFileSize);
            try
            {
                Marshal.WriteIntPtr(log, 8, name);
                Marshal.WriteInt32(log, 28, unchecked((int)(RealTime | EventRecords)));
                Marshal.WriteIntPtr(log, 424, Marshal.GetFunctionPointerForDelegate(callback));
                consumer = OpenTrace(log);
                if (consumer == ulong.MaxValue) throw new Win32Exception(Marshal.GetLastWin32Error());
            }
            finally { Marshal.FreeHGlobal(log); Marshal.FreeHGlobal(name); }
            var handle = consumer;
            reader = new Thread(() => ProcessTrace(new[] { handle }, 1, IntPtr.Zero, IntPtr.Zero)) { IsBackground = true, Name = Session };
            reader.Start();
        }

        // EVENT_RECORD, 64-bit layout. Public for the tests.
        public static bool Parse(IntPtr record, out FrameEvent frame)
        {
            frame = default(FrameEvent);
            var provider = (Guid)Marshal.PtrToStructure(record + 24, typeof(Guid));
            var id = (ushort)Marshal.ReadInt16(record, 40);
            if (provider == Dxgi && id == DxgiPresent) frame.Origin = FrameOrigin.Dxgi;
            else if (provider == D3D9 && id == D3D9Present) frame.Origin = FrameOrigin.D3D9;
            else if (provider == Kernel && id == KernelPresent) frame.Origin = FrameOrigin.Kernel;
            else return false;
            frame.Pid = Marshal.ReadInt32(record, 12);
            frame.Ticks = Marshal.ReadInt64(record, 16);
            if (frame.Origin == FrameOrigin.Kernel) return true;
            var pointer = (Marshal.ReadInt16(record, 4) & 0x20) != 0 ? 4 : 8; // a 32-bit game writes 32-bit pointers
            var data = Marshal.ReadIntPtr(record, 96);
            if ((ushort)Marshal.ReadInt16(record, 86) < pointer + 4) return false;
            frame.Chain = pointer == 4 ? Marshal.ReadInt32(data) : Marshal.ReadInt64(data);
            // DXGI_PRESENT_TEST only asks whether the window is visible: no frame.
            return frame.Origin != FrameOrigin.Dxgi || (Marshal.ReadInt32(data, pointer) & 1) == 0;
        }

        void Enable(Guid provider, ulong keywords, ushort eventId)
        {
            // Only the one event we count: the kernel provider is very busy.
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

        // Stops the session by name; returns the events and buffers it lost.
        static int Control()
        {
            var p = Properties();
            try { return ControlTrace(0, Session, p, StopSession) == 0 ? Marshal.ReadInt32(p, 88) + Marshal.ReadInt32(p, 100) : 0; }
            finally { Marshal.FreeHGlobal(p); }
        }

        static IntPtr Properties()
        {
            var size = PropertiesSize + 2 * 2 * 260;
            var p = Zeroed(size);
            Marshal.WriteInt32(p, 0, size);
            Marshal.WriteInt32(p, 40, 1);       // clock: performance counter
            Marshal.WriteInt32(p, 44, 0x20000); // WNODE_FLAG_TRACED_GUID
            Marshal.WriteInt32(p, 48, 64);      // KB per buffer
            Marshal.WriteInt32(p, 52, 16);
            Marshal.WriteInt32(p, 56, 64);
            Marshal.WriteInt32(p, 64, (int)RealTime);
            Marshal.WriteInt32(p, 68, 1);       // flush every second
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
