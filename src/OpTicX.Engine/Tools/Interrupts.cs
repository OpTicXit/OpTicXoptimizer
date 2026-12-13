using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.Changes;
using OpTicX.Engine.Engine;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Tools
{
    // What Windows gave the device when it started. Support: 1 line, 2 MSI, 4 MSI-X (added together).
    public class InterruptUse { public uint Support; public List<uint> Irqs = new List<uint>(); }

    public class InterruptDevice
    {
        public string Instance, Name, Kind; // gpu, usb, network, disk, audio
        public InterruptUse Use;
        public string Msi, Policy, Mask;    // registry values, Values.Absent when missing
        // Windows numbers message interrupts from the top of the range down; a shared line has a small number.
        public bool UsesMsi => Use.Irqs.Any(i => i > int.MaxValue);
        public bool CanTurnOn => !UsesMsi && (Use.Support & 6) != 0 && Msi != "1";
        public bool WaitsForRestart => !UsesMsi && Msi == "1";
        // A driver with its own policy (NVMe spreads its queues over every core) is left alone.
        public bool CanMove => Kind != "disk" && (Policy == Values.Absent || Policy == "4");
    }

    /// <summary>The Interrupts page: how each PCI device calls the processor, and the registry values Windows documents to change it.</summary>
    public static class Interrupts
    {
        const string EnumRoot = @"HKLM\SYSTEM\CurrentControlSet\Enum\", Management = @"Device Parameters\Interrupt Management\";
        const string MsiKey = Management + "MessageSignaledInterruptProperties", AffinityKey = Management + "Affinity Policy";
        static readonly Regex Key = new Regex(@"\Adevice:(PCI\\[^\\]+\\[^\\]+)\\Device Parameters\\Interrupt Management\\(MessageSignaledInterruptProperties\\MSISupported|Affinity Policy\\DevicePolicy|Affinity Policy\\AssignmentSetOverride)\z");

        // live: null = not present now, or Windows does not say.
        public static IReadOnlyList<InterruptDevice> List(IRegistry reg, Func<string, InterruptUse> live)
        {
            var list = new List<InterruptDevice>();
            foreach (var dev in reg.GetSubKeyNames(EnumRoot + "PCI"))
                foreach (var inst in reg.GetSubKeyNames(EnumRoot + "PCI\\" + dev))
                    try
                    {
                        var id = "PCI\\" + dev + "\\" + inst;
                        var kind = KindOf(reg.GetValue(EnumRoot + id, "ClassGUID") as string, reg.GetValue(EnumRoot + id, "Service") as string);
                        if (kind == null) continue;
                        var use = live(id);
                        if (use == null || use.Irqs.Count == 0) continue;
                        var name = (reg.GetValue(EnumRoot + id, "FriendlyName") ?? reg.GetValue(EnumRoot + id, "DeviceDesc")) as string ?? dev;
                        list.Add(new InterruptDevice { Instance = id, Name = NameOf(name), Kind = kind, Use = use,
                            Msi = Msi(id, reg).ReadCurrent(), Policy = Policy(id, reg).ReadCurrent(), Mask = Mask(id, "02", reg).ReadCurrent() });
                    }
                    catch (Exception e) when (e is InvalidOperationException || e is UnauthorizedAccessException || e is System.Security.SecurityException) { } // an odd device is left out
            return list.OrderBy(d => Array.IndexOf(Kinds, d.Kind)).ThenBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        // "Name", "@oem12.inf,%key%;Name" or "@usb.inf,%key%;%1 USB %2 Controller;(Intel(R),3.20)".
        public static string NameOf(string text)
        {
            var p = text.Split(';');
            var last = p[p.Length - 1];
            if (p.Length < 3 || !last.StartsWith("(", StringComparison.Ordinal) || !last.EndsWith(")", StringComparison.Ordinal)) return last;
            var args = last.Substring(1, last.Length - 2).Split(',');
            return Regex.Replace(p[p.Length - 2], "%([1-9])", m => int.Parse(m.Groups[1].Value) is var i && i <= args.Length ? args[i - 1] : "");
        }

        public static readonly string[] Kinds = { "gpu", "usb", "network", "audio", "disk" };

        static string KindOf(string classGuid, string service)
        {
            if (string.Equals(service, "HDAudBus", StringComparison.OrdinalIgnoreCase)) return "audio";
            switch ((classGuid ?? "").ToLowerInvariant())
            {
                case "{4d36e968-e325-11ce-bfc1-08002be10318}": return "gpu";
                case "{36fc9e60-c465-11cf-8056-444553540000}": return "usb";
                case "{4d36e972-e325-11ce-bfc1-08002be10318}": return "network";
                case "{4d36e96c-e325-11ce-bfc1-08002be10318}": return "audio";
                case "{4d36e97b-e325-11ce-bfc1-08002be10318}": case "{4d36e96a-e325-11ce-bfc1-08002be10318}": return "disk";
                default: return null;
            }
        }

        // Same keys as the catalog's device changes, so both share one saved original.
        static IChange Change(string instance, string subkey, string name, string kind, string applied, IRegistry reg) => new DeviceChange(
            new DeviceSpec { Subkey = subkey, Name = name, Kind = kind, Applied = applied, Default = Values.Absent }, instance, EnumRoot + instance, reg);
        static IChange Msi(string instance, IRegistry reg) => Change(instance, MsiKey, "MSISupported", "dword", "1", reg);
        static IChange Policy(string instance, IRegistry reg) => Change(instance, AffinityKey, "DevicePolicy", "dword", "4", reg);
        static IChange Mask(string instance, string mask, IRegistry reg) => Change(instance, AffinityKey, "AssignmentSetOverride", "binary", mask, reg);

        public static void TurnOnMsi(TweakEngine engine, string instance, IRegistry reg) => engine.SetValue(Msi(instance, reg), "1", "interrupts");

        // null = Windows decides. The mask goes first: the policy without it means nothing.
        public static void Move(TweakEngine engine, string instance, int? processor, IRegistry reg)
        {
            IChange policy = Policy(instance, reg), mask = Mask(instance, "02", reg);
            if (processor != null) { engine.SetValue(mask, CpuTopology.Mask(processor.Value), "interrupts"); engine.SetValue(policy, "4", "interrupts"); return; }
            foreach (var c in new[] { policy, mask }) if (!engine.RevertValue(c, "interrupts")) engine.SetValue(c, Values.Absent, "interrupts");
        }

        // Originals saved by this page or by the catalog's USB option.
        public static IReadOnlyList<string> SavedKeys(TweakEngine engine, string instance = null) =>
            engine.SavedKeys(Scope.Machine, "device:PCI\\").Where(k => { var m = Key.Match(k); return m.Success && (instance == null || m.Groups[1].Value == instance); }).ToList();

        public static void Undo(TweakEngine engine, string key, IRegistry reg)
        {
            var m = Key.Match(key);
            if (!m.Success) throw new ArgumentException("not an interrupt key: " + key);
            string id = m.Groups[1].Value, name = m.Groups[2].Value;
            engine.RevertValue(name.EndsWith("MSISupported", StringComparison.Ordinal) ? Msi(id, reg) : name.EndsWith("DevicePolicy", StringComparison.Ordinal) ? Policy(id, reg) : Mask(id, "02", reg), "interrupts");
        }

        // ---- Windows (read only)

        [StructLayout(LayoutKind.Sequential)] struct PropertyKey { public Guid Id; public uint Pid; }
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Locate_DevNodeW(out uint node, string id, uint flags);
        [DllImport("cfgmgr32.dll")] static extern int CM_Get_DevNode_PropertyW(uint node, ref PropertyKey key, out uint type, out uint value, ref uint size, uint flags);
        [DllImport("cfgmgr32.dll")] static extern int CM_Get_First_Log_Conf(out IntPtr conf, uint node, uint flags);
        [DllImport("cfgmgr32.dll")] static extern int CM_Free_Log_Conf_Handle(IntPtr conf);
        [DllImport("cfgmgr32.dll")] static extern int CM_Get_Next_Res_Des(out IntPtr next, IntPtr from, uint resource, out uint got, uint flags);
        [DllImport("cfgmgr32.dll")] static extern int CM_Free_Res_Des_Handle(IntPtr handle);
        [DllImport("cfgmgr32.dll")] static extern int CM_Get_Res_Des_Data(IntPtr handle, byte[] buffer, uint length, uint flags);

        // The resources Windows assigned at start-up, the same ones Device Manager shows.
        public static InterruptUse FromWindows(string instance)
        {
            if (CM_Locate_DevNodeW(out var node, instance, 0) != 0) return null; // not connected now
            var use = new InterruptUse();
            var key = new PropertyKey { Id = new Guid("3ab22e31-8264-4b4e-9af5-a8d2d8e33e62"), Pid = 14 }; // DEVPKEY_PciDevice_InterruptSupport
            uint size = 4;
            if (CM_Get_DevNode_PropertyW(node, ref key, out _, out var support, ref size, 0) == 0) use.Support = support;
            if (CM_Get_First_Log_Conf(out var conf, node, 2 /* ALLOC_LOG_CONF */) != 0) return use;
            var at = conf;
            while (CM_Get_Next_Res_Des(out var next, at, 4 /* ResType_IRQ */, out _, 0) == 0)
            {
                if (at != conf) CM_Free_Res_Des_Handle(at);
                at = next;
                var b = new byte[64]; // IRQ_DES_64: count, type, flags, number, affinity
                if (CM_Get_Res_Des_Data(at, b, (uint)b.Length, 0) == 0) use.Irqs.Add(BitConverter.ToUInt32(b, 12));
            }
            if (at != conf) CM_Free_Res_Des_Handle(at);
            CM_Free_Log_Conf_Handle(conf);
            return use;
        }
    }
}
