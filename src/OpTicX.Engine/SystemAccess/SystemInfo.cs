using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace OpTicX.Engine.SystemAccess
{
    public class SystemInfo
    {
        public int Build { get; private set; }
        // The number after the build (26100.8875): which monthly update is in. 0 = unknown.
        public int Revision { get; set; }
        /// <summary>Whether a monthly update is in; null = unknown. 22621 and 22631 share theirs, and so do 26100, 26200 and 26300.</summary>
        public bool? HasUpdate(int build, int revision) => Revision <= 0 ? (bool?)null : Build / 1000 > build / 1000 || Build >= build && Build / 1000 == build / 1000 && Revision >= revision;
        // As Windows names it; null = unknown.
        public string CpuName { get; set; }
        // Fast and efficiency cores in the same processor.
        public bool HybridCpu { get; set; }
        public bool IsLaptop { get; private set; }
        public List<string> GpuVendors { get; private set; }
        // 0 = unknown.
        public long TotalRamBytes { get; private set; }
        // Windows is on a hard drive: options that only pay off on an SSD are not offered.
        public bool SystemOnHdd { get; set; }
        // As Disks.Kind says; null = unknown.
        public string SystemDisk { get; private set; }
        // What the PC uses (printer, Bluetooth, work account, Remote Desktop). Null = not checked: usage conditions pass.
        public OpTicX.Engine.Tools.ServiceNeeds Needs { get; set; }

        // Read on every check, so Detect and "Refresh" see Tamper Protection switched off by hand.
        public bool TamperProtectionOn => _tamperOn();
        readonly Func<bool> _tamperOn;

        public SystemInfo(int build, bool isLaptop, List<string> gpuVendors, bool tamperProtectionOn = true, long totalRamBytes = 0)
            : this(build, isLaptop, gpuVendors, () => tamperProtectionOn, totalRamBytes) { }

        public SystemInfo(int build, bool isLaptop, List<string> gpuVendors, Func<bool> tamperProtectionOn, long totalRamBytes = 0)
        { Build = build; IsLaptop = isLaptop; GpuVendors = gpuVendors; _tamperOn = tamperProtectionOn; TotalRamBytes = totalRamBytes; }

        // 4 or 0 = off; any other value, or unreadable, = on (the safe assumption).
        public static bool ReadTamperOn(IRegistry reg)
        {
            try
            {
                var v = reg.GetValue(@"HKLM\SOFTWARE\Microsoft\Windows Defender\Features", "TamperProtection");
                return !(v is int i && (i == 4 || i == 0));
            }
            catch { return true; }
        }

        public static SystemInfo Detect()
        {
            int build, revision;
            using (var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            using (var k = hklm.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
            {
                build = int.Parse((string)k.GetValue("CurrentBuildNumber"));
                revision = k.GetValue("UBR") as int? ?? 0;
            }

            string cpu; var hybrid = false;
            using (var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            using (var k = hklm.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0")) cpu = (k?.GetValue("ProcessorNameString") as string)?.Trim();
            try { hybrid = CpuTopology.Read().Select(c => c.Efficiency).Distinct().Count() > 1; }
            catch (Exception) { } // only tells which cards to read

            var laptop = DetectLaptop();

            var reg = new WindowsRegistry();
            var vendors = GpuVendorsNow();
            var disk = OpTicX.Engine.Tools.Disks.SystemKind();
            return new SystemInfo(build, laptop, vendors, () => ReadTamperOn(reg), ReadTotalRam()) { Revision = revision, CpuName = cpu, HybridCpu = hybrid, SystemDisk = disk, SystemOnHdd = disk == "hdd", Needs = OpTicX.Engine.Tools.ServiceNeeds.Detect(reg, laptop) };
        }

        // Whether this PC has a system battery, i.e. a laptop. GetSystemPowerStatus needs no WMI, so it works
        // even where WMI is broken or disabled; Win32_Battery is only a fallback when the API cannot tell.
        internal static bool DetectLaptop()
        {
            try { if (GetSystemPowerStatus(out var p) && p.BatteryFlag != 255 /* unknown */) return p.BatteryFlag != 128 /* no system battery */; }
            catch (Exception) { }
            try { using (var s = new ManagementObjectSearcher("SELECT * FROM Win32_Battery")) using (var r = s.Get()) return r.Count > 0; }
            catch (Exception) { return false; }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct SystemPowerStatus { public byte ACLineStatus, BatteryFlag, BatteryLifePercent, SystemStatusFlag; public int BatteryLifeTime, BatteryFullLifeTime; }
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetSystemPowerStatus(out SystemPowerStatus status);

        // Direct3D answers at once; WMI takes over a second the first time, and the app waits for this. WMI only when Direct3D names no card.
        static List<string> GpuVendorsNow()
        {
            var vendors = new List<string>();
            try { vendors.AddRange(OpTicX.Engine.Hardware.GpuCards.Vendors()); }
            catch (Exception) { } // no Direct3D here
            if (vendors.Count == 0)
                try
                {
                    using (var s = new ManagementObjectSearcher("SELECT Name FROM Win32_VideoController"))
                    using (var r = s.Get())
                        vendors.AddRange(r.Cast<ManagementBaseObject>().Select(o => VendorOf(o["Name"] as string)).Where(v => v != null).Distinct());
                }
                catch (Exception) { } // WMI broken or off: Direct3D already tried, so carry on with no vendor
            return vendors;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct MemoryStatusEx
        {
            public uint dwLength, dwMemoryLoad;
            public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);

        static long ReadTotalRam()
        {
            var m = new MemoryStatusEx { dwLength = (uint)Marshal.SizeOf(typeof(MemoryStatusEx)) };
            return GlobalMemoryStatusEx(ref m) ? (long)m.ullTotalPhys : 0;
        }

        public static string VendorOf(string gpuName)
        {
            if (gpuName == null) return null;
            var n = gpuName.ToLowerInvariant();
            if (n.Contains("nvidia")) return "nvidia";
            if (n.Contains("amd") || n.Contains("radeon")) return "amd";
            if (n.Contains("intel")) return "intel";
            return null;
        }
    }
}
