using System;
using System.Runtime.InteropServices;

namespace OpTicX.App.Mouse
{
    public class PointerState { public int Speed; public bool Acceleration; public int ScrollLines; }

    public interface IPointerSettings { PointerState Read(); void Write(int speed, bool acceleration); }

    // Windows mouse settings of the signed-in user (Control Panel, Mouse): the same values Windows' own dialog writes.
    public class WindowsPointerSettings : IPointerSettings
    {
        const uint GetMouse = 0x0003, SetMouse = 0x0004, GetSpeed = 0x0070, SetSpeed = 0x0071, GetWheel = 0x0068, Save = 0x01 | 0x02;

        public PointerState Read()
        {
            var a = new int[3];
            if (!SpiArray(GetMouse, 0, a, 0)) throw new InvalidOperationException("SPI_GETMOUSE " + Marshal.GetLastWin32Error());
            SpiInt(GetSpeed, 0, out var speed, 0);
            SpiInt(GetWheel, 0, out var lines, 0);
            return new PointerState { Speed = speed, Acceleration = a[2] != 0, ScrollLines = lines };
        }

        public void Write(int speed, bool acceleration)
        {
            if (speed < 1 || speed > 20) throw new ArgumentOutOfRangeException(nameof(speed));
            var a = acceleration ? new[] { 6, 10, 1 } : new[] { 0, 0, 0 }; // 6/10/1 is Windows' default "Enhance pointer precision"
            if (!SpiArray(SetMouse, 0, a, Save)) throw new InvalidOperationException("SPI_SETMOUSE " + Marshal.GetLastWin32Error());
            if (!SystemParametersInfo(SetSpeed, 0, (IntPtr)speed, Save)) throw new InvalidOperationException("SPI_SETMOUSESPEED " + Marshal.GetLastWin32Error());
        }

        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)] static extern bool SpiArray(uint a, uint p, [In, Out] int[] v, uint f);
        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)] static extern bool SpiInt(uint a, uint p, out int v, uint f);
        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)] static extern bool SystemParametersInfo(uint a, uint p, IntPtr v, uint f);
    }
}
