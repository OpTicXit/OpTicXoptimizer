using System.Runtime.InteropServices;

namespace OpTicX.App.Infrastructure
{
    public static class PowerStatus
    {
        [StructLayout(LayoutKind.Sequential)]
        struct SystemPowerStatus { public byte ACLineStatus, BatteryFlag, BatteryLifePercent, SystemStatusFlag; public int BatteryLifeTime, BatteryFullLifeTime; }

        [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out SystemPowerStatus s);

        /// <summary>Charge in %, or null: no battery, or Windows does not know.</summary>
        public static int? BatteryPercent() { SystemPowerStatus s; return GetSystemPowerStatus(out s) && (s.BatteryFlag & 128) == 0 && s.BatteryLifePercent <= 100 ? s.BatteryLifePercent : (int?)null; }

        // ACLineStatus 0 = offline (battery); 1 = online; 255 = unknown, which counts as plugged in.
        public static bool OnBattery() { SystemPowerStatus s; return GetSystemPowerStatus(out s) && s.ACLineStatus == 0; }
    }
}
