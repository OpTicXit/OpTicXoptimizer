using System.ComponentModel;
using System.Runtime.InteropServices;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Tools
{
    /// <summary>Empties the standby list (files Windows keeps in free RAM in case they are needed), like RAMMap's "Empty Standby List".</summary>
    public static class StandbyMemory
    {
        const int SystemMemoryListInformation = 80, MemoryPurgeStandbyList = 4;

        [DllImport("ntdll.dll")] static extern int NtSetSystemInformation(int infoClass, ref int info, int length);
        [DllImport("ntdll.dll")] static extern int RtlNtStatusToDosError(int status);

        // Needs administrator. Throws with Windows' own reason when it cannot.
        public static void Empty()
        {
            Privilege.Enable("SeProfileSingleProcessPrivilege");
            var command = MemoryPurgeStandbyList;
            var status = NtSetSystemInformation(SystemMemoryListInformation, ref command, sizeof(int));
            if (status != 0) throw new Win32Exception(RtlNtStatusToDosError(status));
        }
    }
}
