using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace OpTicX.Engine.SystemAccess
{
    /// <summary>A driver in memory. Size 0 = unknown.</summary>
    public struct LoadedDriver { public ulong Start; public uint Size; public string File; }

    public interface IRoutineTrace
    {
        /// <summary>onRoutine: address of the driver code that ran and how long it held a processor, in µs.</summary>
        void Start(Action<ulong, double> onRoutine);
        int Stop();
        /// <summary>Records of the last recording left out because their times are impossible.</summary>
        int Discarded { get; }
        IReadOnlyList<LoadedDriver> Drivers();
    }

    /// <summary>Every time a driver interrupts the processor (interrupt routines and DPCs), as Windows' kernel reports it. Read only, no driver of our own.</summary>
    public class RoutineTrace : IRoutineTrace
    {
        static readonly Guid PerfInfo = new Guid("ce1dbfb4-137e-4da6-87b0-3f59aa102cbc");
        readonly EtwSession session = new EtwSession("OpTicX-Drivers", 0x20 | 0x40); // DPC and interrupts

        public int Discarded { get; private set; }

        public void Start(Action<ulong, double> onRoutine)
        {
            Discarded = 0;
            var since = long.MinValue;
            session.Start(r =>
            {
                // By the recording's own clock: nothing in it can have begun more than a second before its first record.
                if (since == long.MinValue) since = Marshal.ReadInt64(r, 16) - Stopwatch.Frequency;
                if (!IsRoutine(r)) return;
                if (Parse(r, Stopwatch.Frequency, since, out var routine, out var us)) onRoutine(routine, us);
                else Discarded++;
            });
        }
        public int Stop() => session.Stop();

        // EVENT_RECORD, 64-bit layout. 66, 68 and 69 are DPCs, 67 an interrupt routine: both start with the entry time and the address.
        static bool IsRoutine(IntPtr record)
        {
            var kind = Marshal.ReadByte(record, 45);
            return kind >= 66 && kind <= 69 && (Guid)Marshal.PtrToStructure(record + 24, typeof(Guid)) == PerfInfo;
        }

        /// <summary>since: the earliest entry time that can be true. Windows sometimes sends 0, which would read as hours. Public for the tests.</summary>
        public static bool Parse(IntPtr record, long frequency, long since, out ulong routine, out double microseconds)
        {
            routine = 0; microseconds = 0;
            if (!IsRoutine(record) || (ushort)Marshal.ReadInt16(record, 86) < 16) return false;
            var data = Marshal.ReadIntPtr(record, 96);
            if (data == IntPtr.Zero) return false;
            long entry = Marshal.ReadInt64(data), ticks = Marshal.ReadInt64(record, 16) - entry;
            if (entry <= 0 || entry < since || ticks < 0) return false;
            routine = unchecked((ulong)Marshal.ReadInt64(data, 8));
            microseconds = ticks * 1e6 / frequency;
            return true;
        }

        // SystemModuleInformation: a count, then 296 bytes per driver (start at 16, size at 24, ANSI path at 40).
        public IReadOnlyList<LoadedDriver> Drivers()
        {
            const int Modules = 11, TooSmall = unchecked((int)0xC0000004), Entry = 296;
            Privilege.Enable("SeDebugPrivilege"); // Windows 11 24H2 hides the addresses without it
            var size = 1 << 18;
            while (true)
            {
                var p = Marshal.AllocHGlobal(size);
                try
                {
                    var status = NtQuerySystemInformation(Modules, p, size, out var needed);
                    if (status == TooSmall) { size = Math.Max(size * 2, needed + Entry * 16); continue; } // one may load in between
                    if (status != 0) throw new Win32Exception(RtlNtStatusToDosError(status));
                    var list = new List<LoadedDriver>();
                    for (int i = 0, n = Marshal.ReadInt32(p); i < n; i++)
                    {
                        var at = p + 8 + i * Entry;
                        var start = unchecked((ulong)Marshal.ReadInt64(at, 16));
                        if (start != 0) list.Add(new LoadedDriver { Start = start, Size = unchecked((uint)Marshal.ReadInt32(at, 24)), File = Marshal.PtrToStringAnsi(at + 40) });
                    }
                    return list;
                }
                finally { Marshal.FreeHGlobal(p); }
            }
        }

        [DllImport("ntdll")] static extern int NtQuerySystemInformation(int kind, IntPtr buffer, int size, out int needed);
        [DllImport("ntdll")] static extern int RtlNtStatusToDosError(int status);
    }
}
