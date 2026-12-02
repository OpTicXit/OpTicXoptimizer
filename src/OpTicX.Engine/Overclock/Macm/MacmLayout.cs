namespace OpTicX.Engine.Overclock.Macm
{
    // Offsets of Afterburner's "MACMSharedMemory" block. Every field is a 4-byte little-endian int; entry field i sits at 4*i.
    public static class MacmLayout
    {
        public const string MapName = "MACMSharedMemory";
        public const int Signature = 0x4D41434D; // "MACM"; 0xDEAD while Afterburner tears it down
        public const int FlushCommand = 0x00AB0001;

        public const int OffVersion = 4, OffHeaderSize = 8, OffNumEntries = 12, OffEntrySize = 16, OffCommand = 32;
        public const int MinHeaderSize = 36, MinEntrySize = 236, MaxEntries = 16;

        public const int OffGpuId = 3500, GpuIdBytes = 260, GpuIdEntrySize = 3760;

        // First field index (Cur; Min, Max, Def follow) and availability bit of each control.
        public const int CoreClock = 1, MemoryClock = 9, PowerLimit = 43, CoreBoost = 47, MemoryBoost = 51, ThermalLimit = 55;
        public const int FlagCoreClock = 0x1, FlagMemoryClock = 0x4, FlagPowerLimit = 0x400, FlagCoreBoost = 0x800, FlagMemoryBoost = 0x1000, FlagThermalLimit = 0x2000;
    }
}
