using System;
using System.Runtime.InteropServices;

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
        readonly EtwSession session = new EtwSession("OpTicX-Frames");

        static readonly Guid Dxgi = new Guid("ca11c036-0102-4a2d-a6ad-f03cfed5d3c9"), D3D9 = new Guid("783aca0a-790e-4d7f-8451-aa850511c6b9"), Kernel = new Guid("802ec45a-1e99-4b83-9920-87c98277ba9d");
        // Present start in both runtimes, present info in the kernel.
        const ushort DxgiPresent = 42, D3D9Present = 1, KernelPresent = 184;

        public void Start(Action<FrameEvent> onFrame) => session.Start(r => { if (Parse(r, out var f)) onFrame(f); }, () =>
        {
            session.Enable(Dxgi, 0x2, DxgiPresent);
            session.Enable(D3D9, 0x2, D3D9Present);
            session.Enable(Kernel, 0x8000001, KernelPresent);
        });

        public int Stop() => session.Stop();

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
    }
}
