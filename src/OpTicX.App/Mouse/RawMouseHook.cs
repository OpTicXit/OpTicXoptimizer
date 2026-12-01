using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace OpTicX.App.Mouse
{
    // Read-only Raw Input listener: registers for mouse input (also while unfocused) and reports a timestamp per movement event.
    public sealed class RawMouseHook : IDisposable
    {
        const int WM_INPUT = 0x00FF, RIM_TYPEMOUSE = 0;
        const uint RID_INPUT = 0x10000003, RIDEV_REMOVE = 0x1, RIDEV_INPUTSINK = 0x100;
        const int BufferSize = 64; // RAWINPUT for a mouse is 48 bytes on x64, 40 on x86

        [StructLayout(LayoutKind.Sequential)]
        struct RAWINPUTDEVICE { public ushort usUsagePage; public ushort usUsage; public uint dwFlags; public IntPtr hwndTarget; }

        [StructLayout(LayoutKind.Sequential)]
        struct RAWINPUTHEADER { public uint dwType; public uint dwSize; public IntPtr hDevice; public IntPtr wParam; }

        [StructLayout(LayoutKind.Sequential)]
        struct RAWMOUSE { public ushort usFlags; public uint ulButtons; public uint ulRawButtons; public int lLastX; public int lLastY; public uint ulExtraInformation; }

        [StructLayout(LayoutKind.Sequential)]
        struct RAWINPUT { public RAWINPUTHEADER header; public RAWMOUSE mouse; }

        [DllImport("user32.dll", SetLastError = true)]
        static extern bool RegisterRawInputDevices([In] RAWINPUTDEVICE[] devices, uint count, uint size);

        [DllImport("user32.dll")]
        static extern uint GetRawInputData(IntPtr hRawInput, uint command, IntPtr data, ref uint size, uint headerSize);

        readonly Action<long> onEvent;
        readonly HwndSource source;
        readonly IntPtr buffer = Marshal.AllocHGlobal(BufferSize);
        bool disposed;

        public RawMouseHook(Window window, Action<long> onEvent)
        {
            this.onEvent = onEvent;
            source = HwndSource.FromHwnd(new WindowInteropHelper(window).Handle);
            if (source == null) { Marshal.FreeHGlobal(buffer); throw new InvalidOperationException("window has no handle"); }
            source.AddHook(WndProc);
            if (!Register(RIDEV_INPUTSINK, source.Handle))
            {
                var code = Marshal.GetLastWin32Error();
                source.RemoveHook(WndProc); Marshal.FreeHGlobal(buffer);
                throw new InvalidOperationException("RegisterRawInputDevices failed (Win32 error " + code + ")");
            }
        }

        static bool Register(uint flags, IntPtr target) =>
            RegisterRawInputDevices(new[] { new RAWINPUTDEVICE { usUsagePage = 1, usUsage = 2, dwFlags = flags, hwndTarget = target } }, 1, (uint)Marshal.SizeOf<RAWINPUTDEVICE>());

        IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_INPUT && !disposed)
            {
                var headerSize = (uint)Marshal.SizeOf<RAWINPUTHEADER>();
                uint size = 0;
                if (GetRawInputData(lParam, RID_INPUT, IntPtr.Zero, ref size, headerSize) == 0 && size <= BufferSize && size >= (uint)Marshal.SizeOf<RAWINPUT>()
                    && GetRawInputData(lParam, RID_INPUT, buffer, ref size, headerSize) != uint.MaxValue)
                {
                    var raw = Marshal.PtrToStructure<RAWINPUT>(buffer);
                    if (raw.header.dwType == RIM_TYPEMOUSE && (raw.mouse.lLastX != 0 || raw.mouse.lLastY != 0)) onEvent(Stopwatch.GetTimestamp());
                }
            }
            return IntPtr.Zero; // never handled: the window's own input keeps working
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            source.RemoveHook(WndProc);
            Register(RIDEV_REMOVE, IntPtr.Zero);
            Marshal.FreeHGlobal(buffer);
        }
    }
}
