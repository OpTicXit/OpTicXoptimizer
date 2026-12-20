using System;
using System.Management;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Overclock
{
    public class WmiHardwareSource : IHardwareSource
    {
        public HardwareInfo Read()
        {
            var hw = new HardwareInfo();
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT Name, Manufacturer, NumberOfCores, NumberOfLogicalProcessors FROM Win32_Processor"))
                using (var r = s.Get())
                    foreach (ManagementBaseObject o in r)
                    {
                        hw.Cpu = new CpuInfo { Name = Str(o, "Name"), Manufacturer = Str(o, "Manufacturer"), Cores = Int(o, "NumberOfCores"), Threads = Int(o, "NumberOfLogicalProcessors") };
                        break;
                    }
            }
            catch (Exception) { }
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT Manufacturer, Product FROM Win32_BaseBoard"))
                using (var r = s.Get())
                    foreach (ManagementBaseObject o in r)
                    {
                        hw.Board = new BoardInfo { Manufacturer = Str(o, "Manufacturer"), Product = Str(o, "Product") };
                        break;
                    }
            }
            catch (Exception) { }
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT Capacity, SMBIOSMemoryType, FormFactor, Manufacturer, PartNumber, Speed, ConfiguredClockSpeed, DeviceLocator, BankLabel FROM Win32_PhysicalMemory"))
                using (var r = s.Get())
                    foreach (ManagementBaseObject o in r)
                    {
                        var m = new RamModule
                        {
                            CapacityBytes = o["Capacity"] == null ? 0 : Convert.ToInt64(o["Capacity"]),
                            SmbiosMemoryType = Int(o, "SMBIOSMemoryType"), FormFactor = Int(o, "FormFactor"),
                            Manufacturer = Str(o, "Manufacturer"), PartNumber = Str(o, "PartNumber"),
                            SpeedMts = Int(o, "Speed"), ConfiguredMts = Int(o, "ConfiguredClockSpeed"),
                            DeviceLocator = Str(o, "DeviceLocator"), BankLabel = Str(o, "BankLabel")
                        };
                        hw.Ram.Add(m);
                        hw.TotalRamBytes += m.CapacityBytes;
                    }
            }
            catch (Exception) { }
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT Name FROM Win32_VideoController"))
                using (var r = s.Get())
                    foreach (ManagementBaseObject o in r)
                    {
                        var n = Str(o, "Name");
                        hw.Gpus.Add(new GpuInfo { Name = n, Vendor = SystemInfo.VendorOf(n) });
                    }
            }
            catch (Exception) { }
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT * FROM Win32_Battery"))
                using (var r = s.Get()) hw.IsLaptop = r.Count > 0;
            }
            catch (Exception) { }
            return hw;
        }

        static string Str(ManagementBaseObject o, string p) => (o[p] as string)?.Trim();
        static int Int(ManagementBaseObject o, string p) => o[p] == null ? 0 : Convert.ToInt32(o[p]);
    }
}
