using System;
using System.Collections.Generic;
using System.Management;
using Microsoft.Win32;

namespace OpTicX.Engine.SystemAccess
{
    public class SystemInfo
    {
        public int Build { get; private set; }
        public bool IsLaptop { get; private set; }
        public List<string> GpuVendors { get; private set; }

        public SystemInfo(int build, bool isLaptop, List<string> gpuVendors)
        { Build = build; IsLaptop = isLaptop; GpuVendors = gpuVendors; }

        public static SystemInfo Detect()
        {
            int build;
            using (var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            using (var k = hklm.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                build = int.Parse((string)k.GetValue("CurrentBuildNumber"));

            bool laptop;
            using (var s = new ManagementObjectSearcher("SELECT * FROM Win32_Battery"))
            using (var r = s.Get()) laptop = r.Count > 0;

            var vendors = new List<string>();
            using (var s = new ManagementObjectSearcher("SELECT Name FROM Win32_VideoController"))
            using (var r = s.Get())
                foreach (ManagementBaseObject o in r)
                {
                    var v = VendorOf(o["Name"] as string);
                    if (v != null && !vendors.Contains(v)) vendors.Add(v);
                }
            return new SystemInfo(build, laptop, vendors);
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
