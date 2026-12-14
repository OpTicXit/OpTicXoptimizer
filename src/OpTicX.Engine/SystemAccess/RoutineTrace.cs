using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace OpTicX.Engine.SystemAccess
{
    public interface IRoutineTrace
    {
        /// <summary>onRoutine: address of the driver code that ran and how long it held a processor, in µs.</summary>
        void Start(Action<ulong, double> onRoutine);
        int Stop();
        /// <summary>Loaded drivers: address where each starts, and its file.</summary>
        IReadOnlyList<KeyValuePair<ulong, string>> Drivers();
    }

    /// <summary>Every time a driver interrupts the processor (interrupt routines and DPCs), as Windows' kernel reports it. Read only, no driver of our own.</summary>
    public class RoutineTrace : IRoutineTrace
    {
        static readonly Guid PerfInfo = new Guid("ce1dbfb4-137e-4da6-87b0-3f59aa102cbc");
        readonly EtwSession session = new EtwSession("OpTicX-Drivers", 0x20 | 0x40); // DPC and interrupts

        public void Start(Action<ulong, double> onRoutine) => session.Start(r => { if (Parse(r, Stopwatch.Frequency, out var routine, out var us)) onRoutine(routine, us); });
        public int Stop() => session.Stop();

        // EVENT_RECORD, 64-bit layout. 66, 68 and 69 are DPCs, 67 an interrupt routine: both start with the entry time and the address. Public for the tests.
        public static bool Parse(IntPtr record, long frequency, out ulong routine, out double microseconds)
        {
            routine = 0; microseconds = 0;
            var kind = Marshal.ReadByte(record, 45);
            if (kind < 66 || kind > 69 || (ushort)Marshal.ReadInt16(record, 86) < 16 || (Guid)Marshal.PtrToStructure(record + 24, typeof(Guid)) != PerfInfo) return false;
            var data = Marshal.ReadIntPtr(record, 96);
            var ticks = Marshal.ReadInt64(record, 16) - Marshal.ReadInt64(data);
            if (ticks < 0) return false;
            routine = unchecked((ulong)Marshal.ReadInt64(data, 8));
            microseconds = ticks * 1e6 / frequency;
            return true;
        }

        public IReadOnlyList<KeyValuePair<ulong, string>> Drivers()
        {
            Privilege.Enable("SeDebugPrivilege"); // Windows 11 24H2 hides the addresses without it
            var bases = new IntPtr[4096];
            if (!EnumDeviceDrivers(bases, bases.Length * IntPtr.Size, out var bytes)) throw new Win32Exception();
            var list = new List<KeyValuePair<ulong, string>>();
            for (var i = 0; i < Math.Min(bytes / IntPtr.Size, bases.Length); i++)
            {
                var name = new StringBuilder(520);
                if (bases[i] != IntPtr.Zero && GetDeviceDriverFileName(bases[i], name, name.Capacity) > 0) list.Add(new KeyValuePair<ulong, string>(unchecked((ulong)bases[i].ToInt64()), name.ToString()));
            }
            return list;
        }

        [DllImport("psapi", SetLastError = true)] static extern bool EnumDeviceDrivers([Out] IntPtr[] bases, int size, out int needed);
        [DllImport("psapi", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "GetDeviceDriverFileNameW")] static extern int GetDeviceDriverFileName(IntPtr imageBase, StringBuilder name, int size);
    }
}
