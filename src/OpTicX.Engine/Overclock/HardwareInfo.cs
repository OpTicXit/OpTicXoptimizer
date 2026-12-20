using System.Collections.Generic;

namespace OpTicX.Engine.Overclock
{
    public class CpuInfo { public string Name { get; set; } public string Manufacturer { get; set; } public int Cores { get; set; } public int Threads { get; set; } }
    public class BoardInfo { public string Manufacturer { get; set; } public string Product { get; set; } }

    public class RamModule
    {
        public long CapacityBytes { get; set; }
        public int SmbiosMemoryType { get; set; } // 24 DDR3, 26 DDR4, 34 DDR5
        public int FormFactor { get; set; }       // 8 DIMM, 12 SODIMM
        public string Manufacturer { get; set; }
        public string PartNumber { get; set; }
        public int SpeedMts { get; set; }
        public int ConfiguredMts { get; set; }
        public string DeviceLocator { get; set; } // slot name, e.g. ChannelA-DIMM1, DIMM_A2
        public string BankLabel { get; set; }     // e.g. P0 CHANNEL A, BANK 0
    }

    public class GpuInfo { public string Name { get; set; } public string Vendor { get; set; } } // nvidia|amd|intel|null

    public class HardwareInfo
    {
        public CpuInfo Cpu { get; set; }
        public BoardInfo Board { get; set; }
        public List<RamModule> Ram { get; set; } = new List<RamModule>();
        public List<GpuInfo> Gpus { get; set; } = new List<GpuInfo>();
        public bool IsLaptop { get; set; }
        public long TotalRamBytes { get; set; }
    }
}
