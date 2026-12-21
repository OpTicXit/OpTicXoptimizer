using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Tools
{
    /// <summary>One physical disk as Windows' storage layer sees it.</summary>
    public class DiskInfo
    {
        public int Number;
        public string Model = "";
        public long Bytes;
        public string Kind;            // hdd, ssd, nvme, usb, unknown
        public List<string> Letters = new List<string>();
        public bool System;            // holds Windows
        public int Health;             // 0 healthy, 1 warning, 2 unhealthy, other unknown
        public int? Wear, Temperature, Hours; // SMART; null = not reported
        public long? ReadErrors;
        public bool Internal => Kind == "hdd" || Kind == "ssd" || Kind == "nvme";
    }

    public class SpeedResult { public double ReadMBs, WriteMBs, RandomMBs; }

    public static class Disks
    {
        const string Ns = @"root\Microsoft\Windows\Storage";

        /// <summary>MSFT_PhysicalDisk: MediaType 3 = HDD, 4 = SSD; BusType 7 = USB, 17 = NVMe. M.2 is a slot, not a type: Windows cannot tell it apart.</summary>
        public static string Kind(int media, int bus, int spindle)
        {
            if (bus == 7 || bus == 12 || bus == 13) return "usb";
            if (bus == 17) return "nvme";
            if (media == 3 || media == 0 && spindle > 0) return "hdd";
            if (media == 4 || media == 5) return "ssd";
            return "unknown";
        }

        public static IReadOnlyList<DiskInfo> Read()
        {
            var system = Path.GetPathRoot(Environment.SystemDirectory).Substring(0, 1).ToUpperInvariant();
            var letters = new Dictionary<int, List<string>>();
            var scope = new ManagementScope(Ns);
            using (var s = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT DiskNumber, DriveLetter FROM MSFT_Partition")))
                foreach (ManagementObject p in s.Get())
                    using (p)
                    {
                        var l = p["DriveLetter"] is char c && c != '\0' ? c.ToString() : p["DriveLetter"] is ushort u && u != 0 ? ((char)u).ToString() : null;
                        if (l == null) continue;
                        var n = Convert.ToInt32(p["DiskNumber"]);
                        if (!letters.TryGetValue(n, out var list)) letters[n] = list = new List<string>();
                        list.Add(l.ToUpperInvariant());
                    }
            var all = new List<DiskInfo>();
            using (var s = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT * FROM MSFT_PhysicalDisk")))
                foreach (ManagementObject d in s.Get())
                    using (d)
                    {
                        if (!int.TryParse(d["DeviceId"] as string, out var n)) continue;
                        var disk = new DiskInfo
                        {
                            Number = n, Model = ((d["FriendlyName"] as string) ?? "").Trim(), Bytes = Convert.ToInt64(d["Size"] ?? 0L),
                            Kind = Kind(Convert.ToInt32(d["MediaType"] ?? 0), Convert.ToInt32(d["BusType"] ?? 0), Convert.ToInt32(d["SpindleSpeed"] ?? 0)),
                            Health = Convert.ToInt32(d["HealthStatus"] ?? 5),
                        };
                        if (letters.TryGetValue(n, out var l)) disk.Letters = l.OrderBy(x => x).ToList();
                        disk.System = disk.Letters.Contains(system);
                        try
                        {
                            // Only readable as administrator; without it the card just shows no SMART line.
                            foreach (ManagementObject r in d.GetRelated("MSFT_StorageReliabilityCounter"))
                                using (r)
                                {
                                    disk.Wear = Int(r["Wear"]); disk.Temperature = Int(r["Temperature"]); disk.Hours = Int(r["PowerOnHours"]);
                                    disk.ReadErrors = r["ReadErrorsUncorrected"] == null ? (long?)null : Convert.ToInt64(r["ReadErrorsUncorrected"]);
                                }
                        }
                        catch (Exception) { }
                        all.Add(disk);
                    }
            return all.OrderByDescending(d => d.System).ThenBy(d => d.Number).ToList();
        }

        static int? Int(object v) => v == null ? (int?)null : Convert.ToInt32(v);

        /// <summary>Kind of the disk with Windows; null when it cannot be read (a stripped Windows without the storage provider).</summary>
        public static string SystemKind()
        {
            try { return Read().FirstOrDefault(d => d.System)?.Kind; }
            catch (Exception) { return null; }
        }

        /// <summary>Defragments a hard drive or sends TRIM to an SSD: Windows picks what fits the disk.</summary>
        public static bool Optimize(ICommandRunner slow, string letter)
        {
            if (letter == null || letter.Length != 1 || !char.IsLetter(letter[0])) throw new ArgumentException("letter");
            return slow.Run("defrag.exe", letter + ": /O /U").ExitCode == 0;
        }

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr sec, uint creation, uint flags, IntPtr template);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool ReadFile(SafeFileHandle h, IntPtr buf, int count, out int done, IntPtr ov);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool WriteFile(SafeFileHandle h, IntPtr buf, int count, out int done, IntPtr ov);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool SetFilePointerEx(SafeFileHandle h, long dist, IntPtr newPos, uint method);
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr VirtualAlloc(IntPtr addr, UIntPtr size, uint type, uint protect);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool VirtualFree(IntPtr addr, UIntPtr size, uint type);

        /// <summary>Writes then reads a test file without Windows' cache, and reads 4 KB blocks at random for two seconds. The file is always deleted.</summary>
        public static SpeedResult Speed(string folder, long bytes = 256L << 20)
        {
            const int block = 1 << 20, small = 4096;
            const uint read = 0x80000000, write = 0x40000000, noBuffering = 0x20000000, writeThrough = 0x80000000, deleteOnClose = 0x04000000;
            var file = Path.Combine(folder, "opticx-speed-" + Guid.NewGuid().ToString("N") + ".tmp");
            var buf = VirtualAlloc(IntPtr.Zero, (UIntPtr)block, 0x3000, 0x04); // page-aligned, as unbuffered I/O needs
            if (buf == IntPtr.Zero) throw new OutOfMemoryException();
            try
            {
                var rnd = new Random(7); var fill = new byte[block]; rnd.NextBytes(fill); Marshal.Copy(fill, 0, buf, block); // random data: no compression gain
                var res = new SpeedResult();
                using (var h = CreateFile(file, read | write, 0, IntPtr.Zero, 1, noBuffering | writeThrough | deleteOnClose, IntPtr.Zero))
                {
                    if (h.IsInvalid) throw new IOException("Cannot create the test file (" + Marshal.GetLastWin32Error() + ")");
                    var sw = Stopwatch.StartNew();
                    for (long done = 0; done < bytes; done += block) Check(WriteFile(h, buf, block, out _, IntPtr.Zero));
                    res.WriteMBs = Mb(bytes, sw);
                    Check(SetFilePointerEx(h, 0, IntPtr.Zero, 0));
                    sw.Restart();
                    for (long done = 0; done < bytes; done += block) Check(ReadFile(h, buf, block, out _, IntPtr.Zero));
                    res.ReadMBs = Mb(bytes, sw);
                    long count = 0, blocks = bytes / small;
                    sw.Restart();
                    while (sw.ElapsedMilliseconds < 2000)
                    {
                        Check(SetFilePointerEx(h, rnd.Next((int)Math.Min(int.MaxValue, blocks)) * (long)small, IntPtr.Zero, 0));
                        Check(ReadFile(h, buf, small, out _, IntPtr.Zero)); count++;
                    }
                    res.RandomMBs = Mb(count * small, sw);
                }
                return res;
            }
            finally { VirtualFree(buf, UIntPtr.Zero, 0x8000); if (File.Exists(file)) File.Delete(file); }
        }

        static void Check(bool ok) { if (!ok) throw new IOException("Disk test failed (" + Marshal.GetLastWin32Error() + ")"); }
        static double Mb(long bytes, Stopwatch sw) => bytes / 1048576.0 / Math.Max(0.001, sw.Elapsed.TotalSeconds);
    }
}
