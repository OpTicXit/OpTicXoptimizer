using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace OpTicX.Engine.Tools
{
    /// <summary>Empties the standby list (files Windows keeps in free RAM in case they are needed), like RAMMap's "Empty Standby List".</summary>
    public static class StandbyMemory
    {
        const int SystemMemoryListInformation = 80, MemoryPurgeStandbyList = 4;

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        struct TokenPrivileges { public int Count; public long Luid; public int Attributes; }

        [DllImport("ntdll.dll")] static extern int NtSetSystemInformation(int infoClass, ref int info, int length);
        [DllImport("ntdll.dll")] static extern int RtlNtStatusToDosError(int status);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool OpenProcessToken(IntPtr process, int access, out IntPtr token);
        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool LookupPrivilegeValue(string system, string name, out long luid);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool AdjustTokenPrivileges(IntPtr token, bool disableAll, ref TokenPrivileges state, int length, IntPtr previous, IntPtr returned);
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);

        // Needs administrator. Throws with Windows' own reason when it cannot.
        public static void Empty()
        {
            if (!OpenProcessToken(GetCurrentProcess(), 0x20 /* ADJUST_PRIVILEGES */, out var token)) throw new Win32Exception();
            try
            {
                var p = new TokenPrivileges { Count = 1, Attributes = 2 /* enabled */ };
                if (!LookupPrivilegeValue(null, "SeProfileSingleProcessPrivilege", out p.Luid)) throw new Win32Exception();
                AdjustTokenPrivileges(token, false, ref p, 0, IntPtr.Zero, IntPtr.Zero);
                var error = Marshal.GetLastWin32Error(); // true is returned even when the privilege was not granted
                if (error != 0) throw new Win32Exception(error);
            }
            finally { CloseHandle(token); }
            var command = MemoryPurgeStandbyList;
            var status = NtSetSystemInformation(SystemMemoryListInformation, ref command, sizeof(int));
            if (status != 0) throw new Win32Exception(RtlNtStatusToDosError(status));
        }
    }
}
