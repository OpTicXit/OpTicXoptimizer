using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;
using OpTicX.Engine.Tools;

namespace OpTicX.Engine.SystemAccess
{
    /// <summary>USB mice, pads and keyboards: what each one asks for, its lower filters and its restart.</summary>
    public class UsbPorts : IUsbPorts
    {
        const string EnumRoot = @"HKLM\SYSTEM\CurrentControlSet\Enum\";
        readonly IRegistry _reg;
        public UsbPorts(IRegistry reg) { _reg = reg; }

        // ---- list (read only)

        public IReadOnlyList<RateDevice> List()
        {
            var list = new List<RateDevice>();
            foreach (var dev in _reg.GetSubKeyNames(EnumRoot + "USB"))
            {
                if (dev.IndexOf("&MI_", StringComparison.OrdinalIgnoreCase) >= 0) continue; // a part of a composite device: the filter goes on the whole one
                foreach (var inst in _reg.GetSubKeyNames(EnumRoot + "USB\\" + dev))
                {
                    var id = "USB\\" + dev + "\\" + inst;
                    if (CM_Locate_DevNodeW(out var node, id, 0) != 0) continue; // not connected now
                    var kind = KindOf(node);
                    if (kind == null) continue;
                    var d = new RateDevice { Instance = id, Kind = kind, Name = NameOf(node, id) };
                    try { Ask(node, d); } catch (Exception e) when (e is Win32Exception || e is IOException || e is UnauthorizedAccessException) { } // speed unknown: listed without rates
                    list.Add(d);
                }
            }
            return list.OrderBy(d => Array.IndexOf(Kinds, d.Kind)).ThenBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        public static readonly string[] Kinds = { "pad", "mouse", "keyboard" };

        // By what hangs from it. A gaming mouse also has a keyboard part, so the first of Kinds wins.
        string KindOf(uint node)
        {
            var found = new HashSet<string>();
            void Walk(uint n, int depth)
            {
                var id = Id(n);
                if (id == null) return;
                var cls = (_reg.GetValue(EnumRoot + id, "ClassGUID") as string ?? "").ToLowerInvariant();
                if (cls == "{36fc9e60-c465-11cf-8056-444553540000}" && depth > 0) return; // another USB device behind a hub
                if (cls == "{d61ca365-5af4-4486-998b-9db734c6ca3e}") found.Add("pad"); // Xbox controllers
                var hw = _reg.GetValue(EnumRoot + id, "HardwareID") as string[] ?? new string[0];
                if (hw.Any(h => h.EndsWith("UP:0001_U:0004", StringComparison.OrdinalIgnoreCase) || h.EndsWith("UP:0001_U:0005", StringComparison.OrdinalIgnoreCase))) found.Add("pad");
                if (cls == "{4d36e96f-e325-11ce-bfc1-08002be10318}") found.Add("mouse");
                if (cls == "{4d36e96b-e325-11ce-bfc1-08002be10318}") found.Add("keyboard");
                if (depth < 4 && CM_Get_Child(out var c, n, 0) == 0) do Walk(c, depth + 1); while (CM_Get_Sibling(out c, c, 0) == 0);
            }
            var service = _reg.GetValue(EnumRoot + Id(node), "Service") as string ?? "";
            if (service.StartsWith("USBHUB", StringComparison.OrdinalIgnoreCase)) return null;
            Walk(node, 0);
            return Kinds.FirstOrDefault(found.Contains);
        }

        string NameOf(uint node, string id)
        {
            var key = new PropertyKey { Id = new Guid("540b947e-8b40-45bc-a8a2-6a0b894cbda2"), Pid = 4 }; // the name the device itself gives
            var b = new byte[512]; var size = (uint)b.Length;
            if (CM_Get_DevNode_PropertyW(node, ref key, out _, b, ref size, 0) == 0 && size > 4) return Encoding.Unicode.GetString(b, 0, (int)size).TrimEnd('\0').Trim();
            return Interrupts.NameOf((_reg.GetValue(EnumRoot + id, "FriendlyName") ?? _reg.GetValue(EnumRoot + id, "DeviceDesc")) as string ?? id);
        }

        static string Id(uint node) { var s = new StringBuilder(400); return CM_Get_Device_IDW(node, s, s.Capacity, 0) == 0 ? s.ToString() : null; }

        // Speed and interval from the hub the device is plugged into: the hub answers with what the device says, filter or not.
        void Ask(uint node, RateDevice d)
        {
            if (CM_Get_Parent(out var hub, node, 0) != 0) return;
            for (uint up = hub, n = 0; n < 12; n++)
            {
                if (string.Equals(_reg.GetValue(EnumRoot + Id(up), "Service") as string, "USBXHCI", StringComparison.OrdinalIgnoreCase)) { d.Xhci = true; break; }
                if (CM_Get_Parent(out up, up, 0) != 0) break;
            }
            var b = new byte[4]; uint size = 4;
            if (CM_Get_DevNode_Registry_PropertyW(node, 0x1D /* CM_DRP_ADDRESS */, out _, b, ref size, 0) != 0) return;
            var port = BitConverter.ToInt32(b, 0);
            var hubGuid = new Guid("f18a0e88-c30c-11d0-8815-00a0c906bed8");
            var paths = new char[1024];
            if (CM_Get_Device_Interface_ListW(ref hubGuid, Id(hub), paths, (uint)paths.Length, 0) != 0) return;
            var path = new string(paths).Split('\0')[0];
            if (path.Length == 0) return;
            using (var h = CreateFileW(path, 0x40000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
            {
                if (h.IsInvalid) return;
                var info = new byte[35 + 30 * 11]; // USB_NODE_CONNECTION_INFORMATION_EX
                BitConverter.GetBytes(port).CopyTo(info, 0);
                if (!DeviceIoControl(h, 0x220448, info, info.Length, info, info.Length, out var got, IntPtr.Zero) || got < 35) return;
                // The port must hold this very device, not one that took its place.
                var ids = "VID_" + BitConverter.ToUInt16(info, 12).ToString("X4") + "&PID_" + BitConverter.ToUInt16(info, 14).ToString("X4");
                if (d.Instance.IndexOf(ids, StringComparison.OrdinalIgnoreCase) < 0) return;
                var req = new byte[12 + 4096]; // USB_DESCRIPTOR_REQUEST for configuration 0
                BitConverter.GetBytes(port).CopyTo(req, 0);
                req[4] = 0x80; req[5] = 6; req[7] = 2;
                BitConverter.GetBytes((ushort)4096).CopyTo(req, 10);
                if (DeviceIoControl(h, 0x220410, req, req.Length, req, req.Length, out got, IntPtr.Zero)) d.Interval = FastestInput(req.Skip(12).Take(got - 12).ToArray());
                d.Speed = info[23] + 1;
            }
        }

        /// <summary>Shortest bInterval of the interrupt IN endpoints of a configuration descriptor; 0 = none.</summary>
        public static int FastestInput(byte[] c)
        {
            var best = 0;
            for (var i = 0; i + 1 < c.Length && c[i] >= 2; i += c[i])
                if (c[i + 1] == 5 && c[i] >= 7 && i + 6 < c.Length && (c[i + 2] & 0x80) != 0 && (c[i + 3] & 3) == 3 && c[i + 6] > 0 && (best == 0 || c[i + 6] < best)) best = c[i + 6];
            return best;
        }

        // ---- changes

        public void SetLowerFilters(string instance, string[] filters) => With(instance, (IntPtr set, ref DevInfo info) =>
        {
            var b = filters.Length == 0 ? null : Encoding.Unicode.GetBytes(string.Join("\0", filters) + "\0\0");
            if (!SetupDiSetDeviceRegistryPropertyW(set, ref info, 0x12 /* SPDRP_LOWERFILTERS */, b, (uint)(b?.Length ?? 0)) && !(b == null && Marshal.GetLastWin32Error() == 13)) throw new Win32Exception();
        });

        delegate void Work(IntPtr set, ref DevInfo info);
        static void With(string instance, Work work)
        {
            var set = SetupDiCreateDeviceInfoList(IntPtr.Zero, IntPtr.Zero);
            if (set == new IntPtr(-1)) throw new Win32Exception();
            try
            {
                var info = new DevInfo { Size = Marshal.SizeOf(typeof(DevInfo)) };
                if (!SetupDiOpenDeviceInfoW(set, instance, IntPtr.Zero, 0, ref info)) throw new Win32Exception();
                work(set, ref info);
            }
            finally { SetupDiDestroyDeviceInfoList(set); }
        }

        public RestartResult Restart(string instance)
        {
            if (CM_Locate_DevNodeW(out _, instance, 0) != 0) return RestartResult.NotConnected;
            var reboot = false;
            With(instance, (IntPtr set, ref DevInfo info) =>
            {
                var p = new PropChange { Size = 8, Function = 0x12, State = 3 /* DICS_PROPCHANGE */, Scope = 2 /* this hardware profile */ };
                if (!SetupDiSetClassInstallParamsW(set, ref info, ref p, Marshal.SizeOf(typeof(PropChange))) || !SetupDiCallClassInstaller(0x12 /* DIF_PROPERTYCHANGE */, set, ref info)) throw new Win32Exception();
                var ip = new InstallParams { Size = Marshal.SizeOf(typeof(InstallParams)) };
                if (SetupDiGetDeviceInstallParamsW(set, ref info, ref ip)) reboot = (ip.Flags & 0x180) != 0;
            });
            if (reboot) return RestartResult.NeedsReboot;
            for (var i = 0; i < 40; i++) // 10 s
            {
                if (CM_Locate_DevNodeW(out var node, instance, 0) == 0 && CM_Get_DevNode_Status(out var status, out _, node, 0) == 0 && (status & 8 /* DN_STARTED */) != 0 && (status & 0x400 /* DN_HAS_PROBLEM */) == 0) return RestartResult.Started;
                Thread.Sleep(250);
            }
            return RestartResult.Failed;
        }

        // ---- the driver file and Memory Integrity

        /// <summary>Which build a file is. null unless Microsoft signed it and it is SweetLow's 64-bit hidusbf.sys.</summary>
        public static RateBuild? Inspect(string file)
        {
            try
            {
                var v = FileVersionInfo.GetVersionInfo(file);
                if (v.CompanyName != "SweetLow" || !string.Equals(v.OriginalFilename, "hidusbf.sys", StringComparison.OrdinalIgnoreCase) || !IsX64(file) || !SignedByWindows(file)) return null;
                var text = v.FileDescription ?? "";
                return text.Contains("No Patching") ? RateBuild.NoPatch : text.Contains("(1KHz") ? RateBuild.K1 : text.Contains("(2KHz-4KHz") ? RateBuild.K4 : text.Contains("(4KHz-8KHz") ? RateBuild.K8 : (RateBuild?)null;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is CryptographicException) { return null; }
        }

        static bool IsX64(string file)
        {
            using (var r = new BinaryReader(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)))
            {
                if (r.BaseStream.Length < 512 || r.ReadUInt16() != 0x5A4D) return false;
                r.BaseStream.Position = 60; var pe = r.ReadInt32();
                if (pe < 0 || pe > r.BaseStream.Length - 6) return false;
                r.BaseStream.Position = pe;
                return r.ReadUInt32() == 0x4550 && r.ReadUInt16() == 0x8664;
            }
        }

        // The file carries its author's own signature first and Microsoft's second: each one is checked by itself.
        static bool SignedByWindows(string file)
        {
            var fi = new TrustFile { Size = Marshal.SizeOf(typeof(TrustFile)), Path = file };
            IntPtr pFile = Marshal.AllocHGlobal(fi.Size), pWhich = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(TrustWhich)));
            Marshal.StructureToPtr(fi, pFile, false);
            try
            {
                for (var i = 0; i < 4; i++)
                {
                    Marshal.StructureToPtr(new TrustWhich { Size = Marshal.SizeOf(typeof(TrustWhich)), Index = i, Flags = 1 /* only this one */ }, pWhich, false);
                    var data = new TrustData { Size = Marshal.SizeOf(typeof(TrustData)), UI = 2, Choice = 1, File = pFile, State = 1 /* verify */, Flags = 0x1000 /* no downloads */, Signature = pWhich };
                    var action = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
                    var ok = WinVerifyTrust(new IntPtr(-1), ref action, ref data) == 0;
                    try { if (ok && SignerIsWindows(data.StateData)) return true; }
                    finally { data.State = 2 /* close */; WinVerifyTrust(new IntPtr(-1), ref action, ref data); }
                }
                return false;
            }
            finally { Marshal.DestroyStructure(pFile, typeof(TrustFile)); Marshal.FreeHGlobal(pFile); Marshal.FreeHGlobal(pWhich); }
        }

        static bool SignerIsWindows(IntPtr state)
        {
            var prov = WTHelperProvDataFromStateData(state);
            var signer = prov == IntPtr.Zero ? IntPtr.Zero : WTHelperGetProvSignerFromChain(prov, 0, false, 0);
            if (signer == IntPtr.Zero || Marshal.ReadInt32(signer, 12) == 0) return false; // CRYPT_PROVIDER_SGNR: certificates in the chain
            using (var c = new X509Certificate2(Marshal.ReadIntPtr(Marshal.ReadIntPtr(signer, 16), 8))) // first CRYPT_PROVIDER_CERT: its certificate
                return c.GetNameInfo(X509NameType.SimpleName, false) == "Microsoft Windows Hardware Compatibility Publisher" && c.Subject.Contains("O=Microsoft Corporation");
        }

        // On now, or on after the next restart. If Windows does not say, the registry decides.
        public static bool IntegrityOn(IRegistry reg)
        {
            if (reg.GetValue(@"HKLM\SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity", "Enabled") is int i && i == 1) return true;
            try
            {
                using (var q = new ManagementObjectSearcher(@"root\Microsoft\Windows\DeviceGuard", "SELECT SecurityServicesRunning FROM Win32_DeviceGuard"))
                    foreach (ManagementObject o in q.Get()) using (o) if (o["SecurityServicesRunning"] is uint[] on && on.Contains(2u)) return true;
            }
            catch (Exception e) when (e is ManagementException || e is COMException || e is UnauthorizedAccessException) { }
            return false;
        }

        // ---- Windows

        [StructLayout(LayoutKind.Sequential)] struct PropertyKey { public Guid Id; public uint Pid; }
        [StructLayout(LayoutKind.Sequential)] struct DevInfo { public int Size; public Guid Class; public uint Node; public IntPtr Reserved; }
        [StructLayout(LayoutKind.Sequential)] struct PropChange { public int Size, Function, State, Scope, Profile; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct InstallParams { public int Size; public uint Flags, FlagsEx; public IntPtr Parent, Handler, Context, Queue, ClassReserved; public uint Reserved; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Path; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct TrustFile { public int Size; [MarshalAs(UnmanagedType.LPWStr)] public string Path; public IntPtr Handle, Subject; }
        [StructLayout(LayoutKind.Sequential)] struct TrustData { public int Size; public IntPtr Policy, Sip; public uint UI, Revocation, Choice; public IntPtr File; public uint State; public IntPtr StateData, Url; public uint Flags, Context; public IntPtr Signature; }
        [StructLayout(LayoutKind.Sequential)] struct TrustWhich { public int Size, Index, Flags, Others, Verified; public IntPtr Policy; }

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Locate_DevNodeW(out uint node, string id, uint flags);
        [DllImport("cfgmgr32.dll")] static extern int CM_Get_Parent(out uint parent, uint node, uint flags);
        [DllImport("cfgmgr32.dll")] static extern int CM_Get_Child(out uint child, uint node, uint flags);
        [DllImport("cfgmgr32.dll")] static extern int CM_Get_Sibling(out uint next, uint node, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_IDW(uint node, StringBuilder id, int length, uint flags);
        [DllImport("cfgmgr32.dll")] static extern int CM_Get_DevNode_Status(out uint status, out uint problem, uint node, uint flags);
        [DllImport("cfgmgr32.dll")] static extern int CM_Get_DevNode_PropertyW(uint node, ref PropertyKey key, out uint type, byte[] buffer, ref uint size, uint flags);
        [DllImport("cfgmgr32.dll")] static extern int CM_Get_DevNode_Registry_PropertyW(uint node, uint property, out uint type, byte[] buffer, ref uint size, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)] static extern int CM_Get_Device_Interface_ListW(ref Guid kind, string id, [Out] char[] buffer, uint length, uint flags);
        [DllImport("setupapi.dll", SetLastError = true)] static extern IntPtr SetupDiCreateDeviceInfoList(IntPtr kind, IntPtr parent);
        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool SetupDiOpenDeviceInfoW(IntPtr set, string id, IntPtr parent, uint flags, ref DevInfo info);
        [DllImport("setupapi.dll", SetLastError = true)] static extern bool SetupDiSetDeviceRegistryPropertyW(IntPtr set, ref DevInfo info, uint property, byte[] data, uint size);
        [DllImport("setupapi.dll", SetLastError = true)] static extern bool SetupDiSetClassInstallParamsW(IntPtr set, ref DevInfo info, ref PropChange p, int size);
        [DllImport("setupapi.dll", SetLastError = true)] static extern bool SetupDiCallClassInstaller(uint function, IntPtr set, ref DevInfo info);
        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool SetupDiGetDeviceInstallParamsW(IntPtr set, ref DevInfo info, ref InstallParams p);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern SafeFileHandle CreateFileW(string path, uint access, uint share, IntPtr security, uint mode, uint flags, IntPtr template);
        [DllImport("kernel32.dll", SetLastError = true)] static extern bool DeviceIoControl(SafeFileHandle h, uint code, byte[] input, int inputSize, byte[] output, int outputSize, out int got, IntPtr overlapped);
        [DllImport("wintrust.dll", CharSet = CharSet.Unicode)] static extern int WinVerifyTrust(IntPtr window, ref Guid action, ref TrustData data);
        [DllImport("wintrust.dll")] static extern IntPtr WTHelperProvDataFromStateData(IntPtr state);
        [DllImport("wintrust.dll")] static extern IntPtr WTHelperGetProvSignerFromChain(IntPtr prov, int signer, bool counter, int index);
    }
}
