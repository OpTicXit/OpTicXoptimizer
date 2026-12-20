using System;
using System.Collections.Generic;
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
        // Setting name -> current value, as the board maker's WMI lists them (HP, Lenovo, Dell). null = the maker publishes no list.
        // The list can leave out settings the menu does show, so a missing name is not proof on its own.
        public IReadOnlyDictionary<string, string> Settings;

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
            if (f.Uefi == null) f.Uefi = FirmwareType(); // some Windows builds no longer write PEFirmwareType
            f.Settings = MakerSettings();
            return f;
        }

        // Read-only lists; each needs admin rights, which the app has.
        static IReadOnlyDictionary<string, string> MakerSettings()
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            void Add(string name, string value) { name = name?.Trim(); if (!string.IsNullOrEmpty(name) && !d.ContainsKey(name)) d[name] = value?.Trim() ?? ""; }
            All(@"root\HP\InstrumentedBIOS", "SELECT Name, CurrentValue FROM HP_BIOSSetting", o => Add(o["Name"] as string, o["CurrentValue"] as string));
            // Lenovo: "Name,Value" (some add ";[Optional:...]").
            All(@"root\WMI", "SELECT CurrentSetting FROM Lenovo_BiosSetting", o =>
            {
                var s = (o["CurrentSetting"] as string ?? "").Split(';')[0];
                var i = s.IndexOf(',');
                if (i > 0) Add(s.Substring(0, i), s.Substring(i + 1));
            });
            All(@"root\dcim\sysman\biosattributes", "SELECT AttributeName, CurrentValue FROM EnumerationAttribute", o =>
                Add(o["AttributeName"] as string, o["CurrentValue"] is string[] v && v.Length > 0 ? v[0] : o["CurrentValue"] as string));
            return d.Count == 0 ? null : d;
        }

        static void All(string scope, string query, Action<ManagementBaseObject> read)
        {
            try
            {
                using (var s = new ManagementObjectSearcher(scope, query))
                using (var r = s.Get())
                    foreach (ManagementBaseObject o in r) using (o) try { read(o); } catch (Exception) { }
            }
            catch (Exception) { } // namespace or class missing: this maker
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        static extern bool GetFirmwareType(out int type);

        // 1 = BIOS (legacy), 2 = UEFI.
        static bool? FirmwareType()
        {
            try { return GetFirmwareType(out var t) ? t == 2 ? true : t == 1 ? false : (bool?)null : null; }
            catch (Exception) { return null; }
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
