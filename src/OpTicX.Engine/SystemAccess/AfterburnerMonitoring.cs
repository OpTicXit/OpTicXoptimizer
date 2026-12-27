using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Text;

namespace OpTicX.Engine.SystemAccess
{
    /// <summary>
    /// Reads MSI Afterburner's hardware monitoring block (MAHMSharedMemory), read-only. Afterburner reads the
    /// processor's own sensor with its driver, which Windows alone does not offer: far closer than the board's thermal zone.
    /// </summary>
    public static class AfterburnerMonitoring
    {
        public const string MapName = "MAHMSharedMemory";
        const uint Signature = 0x4D41484D; // 'MAHM'
        const int NameLen = 260, DataAt = NameLen * 5, SrcIdAt = DataAt + 20;
        public const uint GpuTemperature = 0, MemoryTemperature = 2, FanTachometer = 0x11, GpuVoltage = 0x40;
        const uint CpuTemperature = 0x80; // MONITORING_SOURCE_ID_CPU_TEMPERATURE

        /// <summary>CPU temperature in °C (the hottest one: there can be one per core, and some without a reading), or null when the block has none (Afterburner closed, source off, old layout).</summary>
        public static double? CpuTemp(byte[] b)
        {
            if (b == null || b.Length < 32 || BitConverter.ToUInt32(b, 0) != Signature) return null;
            uint version = BitConverter.ToUInt32(b, 4);
            int header = BitConverter.ToInt32(b, 8), count = BitConverter.ToInt32(b, 12), size = BitConverter.ToInt32(b, 16);
            if (header < 20 || count <= 0 || count > 512 || size < DataAt + 4) return null;
            double? hottest = null;
            for (var i = 0; i < count; i++)
            {
                var at = header + i * size;
                if (at + size > b.Length) break;
                var cpu = version >= 0x20000 && size >= SrcIdAt + 4
                    ? BitConverter.ToUInt32(b, at + SrcIdAt) == CpuTemperature
                    : Encoding.ASCII.GetString(b, at, NameLen).Split('\0')[0] == "CPU temperature";
                if (!cpu) continue;
                var v = BitConverter.ToSingle(b, at + DataAt);
                if (v > 5 && v < 125 && !(hottest >= v)) hottest = Math.Round(v, 1); // FLT_MAX = no reading
            }
            return hottest;
        }

        /// <summary>One reading of one card (its place in Afterburner's list), or null.</summary>
        public static double? Gpu(byte[] b, int gpu, uint source)
        {
            if (b == null || b.Length < 32 || BitConverter.ToUInt32(b, 0) != Signature || BitConverter.ToUInt32(b, 4) < 0x20000) return null;
            int header = BitConverter.ToInt32(b, 8), count = BitConverter.ToInt32(b, 12), size = BitConverter.ToInt32(b, 16);
            if (header < 20 || count <= 0 || count > 512 || size < SrcIdAt + 4) return null;
            for (var i = 0; i < count; i++)
            {
                var at = header + i * size;
                if (at + size > b.Length) break;
                if (BitConverter.ToUInt32(b, at + SrcIdAt) != source || BitConverter.ToInt32(b, at + SrcIdAt - 4) != gpu) continue;
                var v = BitConverter.ToSingle(b, at + DataAt);
                return v >= 0 && v < 1e6 ? v : (double?)null; // FLT_MAX = no reading
            }
            return null;
        }

        /// <summary>Copies the block into <paramref name="reuse"/> when it fits (read every second: no new buffer each time), or null when Afterburner is not running.</summary>
        public static byte[] TryRead(byte[] reuse = null)
        {
            try
            {
                using (var f = MemoryMappedFile.OpenExisting(MapName, MemoryMappedFileRights.Read))
                using (var v = f.CreateViewStream(0, 0, MemoryMappedFileAccess.Read))
                {
                    var n = (int)Math.Min(v.Length, 4 << 20);
                    var b = reuse != null && reuse.Length == n ? reuse : new byte[n];
                    v.Read(b, 0, b.Length);
                    return b;
                }
            }
            catch (FileNotFoundException) { return null; }
            catch { return null; }
        }
    }
}
