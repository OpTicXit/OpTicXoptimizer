using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;

namespace OpTicX.Engine.SystemAccess
{
    // First: the core's lowest logical processor. Efficiency: higher = faster; all equal when the processor is not a hybrid.
    public class CpuCore { public int Index, First, Threads, Efficiency; }

    /// <summary>Which logical processors share a physical core (Hyper-Threading, SMT) and which cores are the fast ones.</summary>
    public static class CpuTopology
    {
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetLogicalProcessorInformationEx(int relation, byte[] buffer, ref int length);

        // Empty when Windows does not say.
        public static IReadOnlyList<CpuCore> Read()
        {
            var length = 0;
            GetLogicalProcessorInformationEx(0 /* RelationProcessorCore */, null, ref length);
            var buffer = new byte[length];
            return length > 0 && GetLogicalProcessorInformationEx(0, buffer, ref length) ? Parse(buffer, IntPtr.Size) : new CpuCore[0];
        }

        // SYSTEM_LOGICAL_PROCESSOR_INFORMATION_EX: relation, size, flags, efficiency class, 20 reserved bytes, group count, then mask and group.
        // shortcut: only processor group 0 (the first 64 logical processors); add the group to the mask when someone has a bigger PC.
        public static IReadOnlyList<CpuCore> Parse(byte[] b, int pointerSize)
        {
            var list = new List<CpuCore>();
            for (int at = 0, size; at + 32 + pointerSize + 2 <= b.Length; at += size)
            {
                size = BitConverter.ToInt32(b, at + 4);
                if (size <= 0) break;
                var mask = pointerSize == 8 ? BitConverter.ToUInt64(b, at + 32) : BitConverter.ToUInt32(b, at + 32);
                if (BitConverter.ToInt32(b, at) != 0 || mask == 0 || BitConverter.ToUInt16(b, at + 32 + pointerSize) != 0) continue;
                var bits = Enumerable.Range(0, 64).Where(i => (mask >> i & 1) == 1).ToList();
                list.Add(new CpuCore { First = bits[0], Threads = bits.Count, Efficiency = b[at + 9] });
            }
            list = list.OrderBy(c => c.First).ToList();
            for (var i = 0; i < list.Count; i++) list[i].Index = i;
            return list;
        }

        // The first fast core that is not core 0, the one Windows loads most; null with a single core.
        public static CpuCore Best(IReadOnlyList<CpuCore> cores) => cores.Skip(1).OrderByDescending(c => c.Efficiency).ThenBy(c => c.First).FirstOrDefault();

        // AssignmentSetOverride as the registry stores it: a little-endian mask without trailing zero bytes ("02" = processor 1).
        public static string Mask(int processor) => string.Concat(Enumerable.Repeat("00", processor / 8)) + (1 << processor % 8).ToString("x2", CultureInfo.InvariantCulture);

        // The single processor of a mask; null when it holds none or several.
        public static int? Processor(string mask)
        {
            if (mask == null || mask.Length % 2 != 0 || !mask.All(Uri.IsHexDigit)) return null;
            var on = Enumerable.Range(0, mask.Length * 4).Where(i => (byte.Parse(mask.Substring(i / 8 * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) >> i % 8 & 1) == 1).ToList();
            return on.Count == 1 ? on[0] : (int?)null;
        }
    }
}
