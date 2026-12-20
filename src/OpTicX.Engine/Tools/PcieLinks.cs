using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Tools
{
    // Lanes and generation the card is using now and the most it supports. 0 = Windows does not say.
    public class PcieLink
    {
        public string Name;
        public uint Width, MaxWidth, Gen, MaxGen;
        // Fewer lanes than the card supports: a slot wired narrower, a riser, or lanes shared with an M.2 drive.
        // The generation is not compared: cards drop it at rest to save power, and an older board caps it.
        public bool Narrow => Width > 0 && MaxWidth > 0 && Width < MaxWidth;
    }

    /// <summary>The PCI Express link of each graphics card, read only, as GPU-Z shows it.</summary>
    public static class PcieLinks
    {
        const string EnumRoot = @"HKLM\SYSTEM\CurrentControlSet\Enum\", Display = "{4d36e968-e325-11ce-bfc1-08002be10318}";

        // read: null = not connected now (a laptop's card can be switched off).
        public static IReadOnlyList<PcieLink> Gpus(IRegistry reg, Func<string, PcieLink> read)
        {
            var list = new List<PcieLink>();
            foreach (var dev in reg.GetSubKeyNames(EnumRoot + "PCI"))
                foreach (var inst in reg.GetSubKeyNames(EnumRoot + "PCI\\" + dev))
                {
                    var id = "PCI\\" + dev + "\\" + inst;
                    if (!string.Equals(reg.GetValue(EnumRoot + id, "ClassGUID") as string, Display, StringComparison.OrdinalIgnoreCase)) continue;
                    var link = read(id);
                    if (link == null || link.MaxWidth == 0) continue; // integrated graphics have no link of their own
                    link.Name = Interrupts.NameOf((reg.GetValue(EnumRoot + id, "FriendlyName") ?? reg.GetValue(EnumRoot + id, "DeviceDesc")) as string ?? dev);
                    list.Add(link);
                }
            return list;
        }

        [StructLayout(LayoutKind.Sequential)] struct PropertyKey { public Guid Id; public uint Pid; }
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Locate_DevNodeW(out uint node, string id, uint flags);
        [DllImport("cfgmgr32.dll")] static extern int CM_Get_DevNode_PropertyW(uint node, ref PropertyKey key, out uint type, out uint value, ref uint size, uint flags);

        public static PcieLink FromWindows(string instance)
        {
            if (CM_Locate_DevNodeW(out var node, instance, 0) != 0) return null;
            uint Get(uint pid) // DEVPKEY_PciDevice_*: 9 current speed, 10 current width, 11 max speed, 12 max width
            {
                var key = new PropertyKey { Id = new Guid("3ab22e31-8264-4b4e-9af5-a8d2d8e33e62"), Pid = pid };
                uint size = 4;
                return CM_Get_DevNode_PropertyW(node, ref key, out _, out var v, ref size, 0) == 0 ? v : 0;
            }
            return new PcieLink { Gen = Get(9), Width = Get(10), MaxGen = Get(11), MaxWidth = Get(12) };
        }
    }
}
