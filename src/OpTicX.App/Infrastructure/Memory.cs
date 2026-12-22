using System;
using System.Runtime.InteropServices;

namespace OpTicX.App.Infrastructure
{
    public static class Memory
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Status { public int Length, Load; public ulong Total, Free, TotalPage, FreePage, TotalVirtual, FreeVirtual, Extended; }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Status s);
        [DllImport("kernel32.dll")] static extern bool SetProcessWorkingSetSize(IntPtr process, IntPtr min, IntPtr max);
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();

        /// <summary>Under 6 GB: the app skips what is only decoration and reads fewer things at once.</summary>
        public static bool Little { get; } = Read();

        static bool Read()
        {
            var s = new Status { Length = Marshal.SizeOf(typeof(Status)) };
            return GlobalMemoryStatusEx(ref s) && s.Total < 6UL << 30;
        }

        /// <summary>Hidden or minimised, a game may be about to start: hand back the memory not in use. Windows brings back what is needed when the window returns.</summary>
        public static void GiveBack()
        {
            GC.Collect();
            SetProcessWorkingSetSize(GetCurrentProcess(), (IntPtr)(-1), (IntPtr)(-1));
        }
    }
}
