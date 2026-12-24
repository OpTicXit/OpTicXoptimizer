using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace OpTicX.Engine.SystemAccess
{
    /// <summary>NVIDIA's counter of the time the computer has held the card back (NVML field 271, «hardware power brake»). Drivers from 2025 on; older ones read as null.</summary>
    public sealed class NvidiaBrake
    {
        const uint Field = 271;
        bool open;

        /// <summary>Nanoseconds since the card last woke up, all cards added. Null = not told.</summary>
        public ulong? Read()
        {
            try
            {
                if (!open && !(open = nvmlInit_v2() == 0)) return null;
                if (nvmlDeviceGetCount_v2(out var n) != 0) return null;
                ulong sum = 0; var any = false;
                for (uint i = 0; i < n && i < 16; i++)
                {
                    if (nvmlDeviceGetHandleByIndex_v2(i, out var d) != 0) continue;
                    var v = new[] { new FieldValue { Id = Field } };
                    if (nvmlDeviceGetFieldValues(d, 1, v) == 0 && v[0].Return == 0) { sum += v[0].Value; any = true; }
                }
                return any ? sum : (ulong?)null;
            }
            catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException || e is BadImageFormatException) { return null; }
        }

        /// <summary>Lets go of the card, so it can sleep.</summary>
        public void Rest() { if (!open) return; open = false; try { nvmlShutdown(); } catch { } }

        // nvmlFieldValue_t; every value read here is an unsigned 64-bit number.
        [StructLayout(LayoutKind.Sequential)] struct FieldValue { public uint Id, Scope; public long Timestamp, Latency; public int Type, Return; public ulong Value; }
        const string Dll = "nvml.dll";
        [DllImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlInit_v2();
        [DllImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlShutdown();
        [DllImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlDeviceGetCount_v2(out uint n);
        [DllImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr dev);
        [DllImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlDeviceGetFieldValues(IntPtr dev, int n, [In, Out] FieldValue[] v);
    }

    public interface IGpuCurveReader
    {
        /// <summary>What the driver adds to each point of the voltage curve right now, in kHz. Null = it does not say.</summary>
        int[] Offsets(string gpuId);
    }

    /// <summary>
    /// The curve the driver really has, whoever put it there. Afterburner's own copy can be older. Only the driver's «get» calls are used, never a «set» one.
    /// NVIDIA does not document them; a card or driver that answers otherwise reads as null.
    /// </summary>
    public class NvidiaCurve : IGpuCurveReader
    {
        const int Points = 127; // of the core; the ones after belong to the memory

        public int[] Offsets(string gpuId)
        {
            var m = Regex.Match(gpuId ?? "", @"^VEN_10DE&.*&BUS_(\d+)&", RegexOptions.CultureInvariant);
            if (!m.Success) return null;
            try
            {
                if (Fn<Plain>(0x0150E828)() != 0) return null;
                var all = new IntPtr[64];
                if (Fn<Cards>(0xE5AC921F)(all, out var n) != 0) return null;
                for (var i = 0; i < n && i < all.Length; i++)
                {
                    if (Fn<Bus>(0x1BE0B8E5)(all[i], out var bus) != 0 || bus != uint.Parse(m.Groups[1].Value)) continue;
                    // Which points this card has, then what is added to each.
                    var info = Block(0x182C); for (var k = 4; k < 36; k++) info[k] = 0xFF;
                    if (Fn<Buffer>(0x507B4B59)(all[i], info) != 0) return null;
                    var control = Block(0x2420); Array.Copy(info, 4, control, 4, 32);
                    if (Fn<Buffer>(0x23F1B133)(all[i], control) != 0) return null;
                    var l = new List<int>();
                    for (var k = 0; k < Points && (info[4 + k / 8] & 1 << k % 8) != 0; k++) l.Add(BitConverter.ToInt32(control, 68 + 36 * k + 20));
                    return l.Count == 0 ? null : l.ToArray();
                }
                return null;
            }
            catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException || e is BadImageFormatException || e is InvalidOperationException) { return null; }
        }

        static byte[] Block(int size) { var b = new byte[size]; BitConverter.GetBytes(size | 1 << 16).CopyTo(b, 0); return b; }

        static T Fn<T>(uint id)
        {
            var p = QueryInterface(id);
            if (p == IntPtr.Zero) throw new InvalidOperationException("NVIDIA driver: call 0x" + id.ToString("x8") + " missing");
            return Marshal.GetDelegateForFunctionPointer<T>(p);
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Plain();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Cards([Out] IntPtr[] cards, out int n);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Bus(IntPtr card, out uint bus);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] delegate int Buffer(IntPtr card, [In, Out] byte[] block);
        [DllImport("nvapi64.dll", EntryPoint = "nvapi_QueryInterface", CallingConvention = CallingConvention.Cdecl), DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern IntPtr QueryInterface(uint id);
    }
}
