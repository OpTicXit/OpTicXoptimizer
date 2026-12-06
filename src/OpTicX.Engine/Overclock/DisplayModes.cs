using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace OpTicX.Engine.Overclock
{
    public class DisplayInfo
    {
        public string Device;   // \\.\DISPLAY1
        public string Name;     // monitor name when Windows knows it
        public int Width, Height, Hz;
        public int MaxHz;       // highest refresh rate Windows offers at the current resolution
    }

    public interface IDisplayModes
    {
        IReadOnlyList<DisplayInfo> List();
        // Sets the refresh rate at the current resolution; save=false is a trial that a reboot undoes. Returns null on success, else the reason.
        string SetHz(string device, int hz, bool save);
    }

    /// <summary>Monitor refresh rates through the Windows display API. Only modes Windows itself lists are used.</summary>
    public class WindowsDisplayModes : IDisplayModes
    {
        public IReadOnlyList<DisplayInfo> List()
        {
            var list = new List<DisplayInfo>();
            for (uint i = 0; i < 16; i++)
            {
                var dd = new DISPLAY_DEVICE { cb = Marshal.SizeOf(typeof(DISPLAY_DEVICE)) };
                if (!EnumDisplayDevices(null, i, ref dd, 0)) break;
                if ((dd.StateFlags & 1) == 0) continue; // not attached to the desktop
                var cur = NewMode();
                if (!EnumDisplaySettings(dd.DeviceName, -1, ref cur)) continue; // ENUM_CURRENT_SETTINGS
                var max = Modes(dd.DeviceName).Where(m => m.dmPelsWidth == cur.dmPelsWidth && m.dmPelsHeight == cur.dmPelsHeight && m.dmBitsPerPel == cur.dmBitsPerPel)
                    .Select(m => m.dmDisplayFrequency).DefaultIfEmpty(cur.dmDisplayFrequency).Max();
                var mon = new DISPLAY_DEVICE { cb = Marshal.SizeOf(typeof(DISPLAY_DEVICE)) };
                var name = EnumDisplayDevices(dd.DeviceName, 0, ref mon, 0) && !string.IsNullOrWhiteSpace(mon.DeviceString) ? mon.DeviceString : dd.DeviceString;
                list.Add(new DisplayInfo { Device = dd.DeviceName, Name = name, Width = cur.dmPelsWidth, Height = cur.dmPelsHeight, Hz = cur.dmDisplayFrequency, MaxHz = Math.Max(max, cur.dmDisplayFrequency) });
            }
            return list;
        }

        public string SetHz(string device, int hz, bool save)
        {
            var cur = NewMode();
            if (!EnumDisplaySettings(device, -1, ref cur)) return "display not found";
            var target = Modes(device).FirstOrDefault(m => m.dmPelsWidth == cur.dmPelsWidth && m.dmPelsHeight == cur.dmPelsHeight && m.dmBitsPerPel == cur.dmBitsPerPel && m.dmDisplayFrequency == hz);
            if (target.dmSize == 0) return "the display does not offer " + hz + " Hz at this resolution";
            cur.dmDisplayFrequency = hz;
            cur.dmFields = 0x400000; // DM_DISPLAYFREQUENCY
            var test = ChangeDisplaySettingsEx(device, ref cur, IntPtr.Zero, 0x2, IntPtr.Zero); // CDS_TEST
            if (test != 0) return "Windows refused the mode (" + test + ")";
            var r = ChangeDisplaySettingsEx(device, ref cur, IntPtr.Zero, save ? 0x1u : 0u, IntPtr.Zero); // CDS_UPDATEREGISTRY only once kept
            return r == 0 ? null : r == 1 ? "restart needed" : "Windows refused the mode (" + r + ")";
        }

        static IEnumerable<DEVMODE> Modes(string device)
        {
            for (var i = 0; i < 2000; i++)
            {
                var m = NewMode();
                if (!EnumDisplaySettings(device, i, ref m)) yield break;
                yield return m;
            }
        }

        static DEVMODE NewMode() => new DEVMODE { dmSize = (short)Marshal.SizeOf(typeof(DEVMODE)) };

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DISPLAY_DEVICE
        {
            public int cb;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
            public int StateFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
            public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
            public int dmFields, dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
            public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
            public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevices(string device, uint num, ref DISPLAY_DEVICE dd, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettings(string device, int mode, ref DEVMODE dm);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsEx(string device, ref DEVMODE dm, IntPtr hwnd, uint flags, IntPtr param);
    }
}
