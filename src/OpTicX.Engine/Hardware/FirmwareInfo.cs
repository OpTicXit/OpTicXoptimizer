using System;
using System.Globalization;
using System.Management;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Hardware
{
    // null = unknown.
    public class FirmwareInfo
    {
        public string BoardMaker, BoardModel, BiosMaker, BiosVersion;
        public DateTime? BiosDate;
        public bool? Uefi, SecureBoot, Virtualization;
        // Deeper reads for the BIOS page: ECC memory, USB-C ports, Intel AMT (vPro) and Modern Standby (S0ix).
        public bool? Ecc, TypeC, Amt, ModernStandby;

        // WMI CIM_DATETIME: the first 8 characters are yyyyMMdd.
        public static DateTime? ParseWmiDate(string s)
        {
            if (s == null || s.Length < 8) return null;
            return DateTime.TryParseExact(s.Substring(0, 8), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : (DateTime?)null;
        }
    }

    public interface IFirmwareSource { FirmwareInfo Read(); }

    /// <summary>Read-only: WMI for board, BIOS and virtualization; the registry for Secure Boot and boot mode. Each read fails on its own.</summary>
    public class WindowsFirmwareSource : IFirmwareSource
    {
        public const string SecureBootKey = @"HKLM\SYSTEM\CurrentControlSet\Control\SecureBoot\State";
        public const string ControlKey = @"HKLM\SYSTEM\CurrentControlSet\Control";
        readonly IRegistry reg;

        public WindowsFirmwareSource(IRegistry reg) { this.reg = reg; }

        public FirmwareInfo Read()
        {
            var f = new FirmwareInfo();
            Wmi("SELECT Manufacturer, Product FROM Win32_BaseBoard", o => { f.BoardMaker = Str(o, "Manufacturer"); f.BoardModel = Str(o, "Product"); });
            Wmi("SELECT Manufacturer, SMBIOSBIOSVersion, ReleaseDate FROM Win32_BIOS", o =>
            { f.BiosMaker = Str(o, "Manufacturer"); f.BiosVersion = Str(o, "SMBIOSBIOSVersion"); f.BiosDate = FirmwareInfo.ParseWmiDate(Str(o, "ReleaseDate")); });
            Wmi("SELECT VirtualizationFirmwareEnabled FROM Win32_Processor", o => { if (o["VirtualizationFirmwareEnabled"] is bool b) f.Virtualization = b; });
            // With a hypervisor running (Hyper-V, WSL2, VBS / Memory integrity) the processor reports false although it is on in the BIOS.
            Wmi("SELECT HypervisorPresent FROM Win32_ComputerSystem", o => { if (o["HypervisorPresent"] is bool h && h) f.Virtualization = true; });
            Wmi("SELECT MemoryErrorCorrection FROM Win32_PhysicalMemoryArray", o =>
            { try { var v = Convert.ToInt32(o["MemoryErrorCorrection"]); f.Ecc = v >= 5 && v <= 7 ? true : v == 3 ? false : (bool?)null; } catch { } }); // 3 none, 5-7 ECC
            f.TypeC = Any("SELECT Name FROM Win32_PnPEntity WHERE Name LIKE '%UCSI%' OR Name LIKE '%Type-C%' OR Name LIKE '%USB-C%'");
            f.Amt = Any("SELECT Name FROM Win32_PnPEntity WHERE Name LIKE '%Active Management%'");
            f.ModernStandby = AoAc();
            ReadFlags(f);
            return f;
        }

        [System.Runtime.InteropServices.DllImport("powrprof.dll")]
        [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.U1)]
        static extern bool GetPwrCapabilities(IntPtr caps);

        // SYSTEM_POWER_CAPABILITIES.AoAc is the 21st one-byte field (offset 20).
        static bool? AoAc()
        {
            var buf = System.Runtime.InteropServices.Marshal.AllocHGlobal(256);
            try { return GetPwrCapabilities(buf) ? System.Runtime.InteropServices.Marshal.ReadByte(buf, 20) != 0 : (bool?)null; }
            catch (Exception) { return null; }
            finally { System.Runtime.InteropServices.Marshal.FreeHGlobal(buf); }
        }

        static bool? Any(string query)
        {
            try
            {
                using (var s = new ManagementObjectSearcher(query))
                using (var r = s.Get())
                    foreach (ManagementBaseObject o in r) { o.Dispose(); return true; }
                return false;
            }
            catch (Exception) { return null; }
        }

        public void ReadFlags(FirmwareInfo f)
        {
            var sb = Int(SecureBootKey, "UEFISecureBootEnabled");
            f.SecureBoot = sb == 1 ? true : sb == 0 ? false : (bool?)null;
            var pe = Int(ControlKey, "PEFirmwareType");
            f.Uefi = pe == 2 ? true : pe == 1 ? false : (bool?)null;
        }

        int? Int(string path, string name)
        {
            try { return reg.GetValue(path, name) is int i ? i : (int?)null; } catch { return null; }
        }

        static void Wmi(string query, Action<ManagementBaseObject> read)
        {
            try
            {
                using (var s = new ManagementObjectSearcher(query))
                using (var r = s.Get())
                    foreach (ManagementBaseObject o in r) { read(o); break; }
            }
            catch (Exception) { }
        }

        static string Str(ManagementBaseObject o, string p) => (o[p] as string)?.Trim();
    }
}
