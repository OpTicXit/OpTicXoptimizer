using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace OpTicX.Engine.SystemAccess
{
    /// <summary>Turns on a right this process already has but Windows leaves off. Throws with Windows' own reason when it was not granted.</summary>
    public static class Privilege
    {
        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        struct TokenPrivileges { public int Count; public long Luid; public int Attributes; }

        [DllImport("advapi32.dll", SetLastError = true)] static extern bool OpenProcessToken(IntPtr process, int access, out IntPtr token);
        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool LookupPrivilegeValue(string system, string name, out long luid);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool AdjustTokenPrivileges(IntPtr token, bool disableAll, ref TokenPrivileges state, int length, IntPtr previous, IntPtr returned);
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);

        public static void Enable(string name)
        {
            if (!OpenProcessToken(GetCurrentProcess(), 0x20 /* ADJUST_PRIVILEGES */, out var token)) throw new Win32Exception();
            try
            {
                var p = new TokenPrivileges { Count = 1, Attributes = 2 /* enabled */ };
                if (!LookupPrivilegeValue(null, name, out p.Luid)) throw new Win32Exception();
                AdjustTokenPrivileges(token, false, ref p, 0, IntPtr.Zero, IntPtr.Zero);
                var error = Marshal.GetLastWin32Error(); // true is returned even when the privilege was not granted
                if (error != 0) throw new Win32Exception(error);
            }
            finally { CloseHandle(token); }
        }
    }
}
