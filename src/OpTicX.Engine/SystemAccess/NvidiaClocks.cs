using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace OpTicX.Engine.SystemAccess
{
    /// <summary>What NVIDIA's own management library (NVML, shipped with the driver) lets change beyond Afterburner. A null range = this card does not offer it.</summary>
    public class GpuClockRange
    {
        /// <summary>MHz the core and the memory can be held at.</summary>
        public int? CoreMin, CoreMax, MemoryMax;
        /// <summary>Watts. Only when the card also says which limit it has now: without that there is no way back.</summary>
        public int? PowerNow, PowerMin, PowerMax, PowerDefault;
    }

    /// <summary>gpuId is Afterburner's (VEN_…&amp;BUS_1&amp;DEV_0&amp;FN_0). Every setting is gone after a restart, says NVIDIA's documentation. Each call returns null when it went well, or why not.</summary>
    public interface IGpuClocks
    {
        GpuClockRange Read(string gpuId); // null = not an NVIDIA card, or no driver
        string LockCore(string gpuId, int min, int max);
        string FreeCore(string gpuId);
        string LockMemory(string gpuId, int mhz);
        string FreeMemory(string gpuId);
        string SetPower(string gpuId, int watts);
    }

    public class NvidiaClocks : IGpuClocks
    {
        const string Dll = "nvml.dll";
        bool? ready;

        static string BusId(string gpuId)
        {
            var m = Regex.Match(gpuId ?? "", @"^VEN_10DE&.*&BUS_(\d+)&DEV_(\d+)&FN_(\d+)$", RegexOptions.CultureInvariant);
            return m.Success ? string.Format(CultureInfo.InvariantCulture, "00000000:{0:X2}:{1:X2}.{2}", int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), m.Groups[3].Value) : null;
        }

        // Never throws: an old driver without a call reads as "not offered".
        string With(string gpuId, Func<IntPtr, int> call)
        {
            var bus = BusId(gpuId);
            if (bus == null) return "not an NVIDIA card";
            try
            {
                if (ready == null) ready = nvmlInit_v2() == 0;
                if (ready != true) return "NVML did not start";
                var rc = nvmlDeviceGetHandleByPciBusId_v2(bus, out var d);
                if (rc == 0) rc = call(d);
                return rc == 0 ? null : rc == 3 ? "not supported by this card" : rc == 4 ? "administrator rights needed" : "NVML error " + rc;
            }
            catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException || e is BadImageFormatException) { ready = ready ?? false; return e.Message; }
        }

        public GpuClockRange Read(string gpuId)
        {
            var r = new GpuClockRange();
            uint a = 0, b = 0;
            if (With(gpuId, d => nvmlDeviceGetMaxClockInfo(d, 0, out a)) != null) return null;
            r.CoreMin = 210; r.CoreMax = (int)a; // 210 MHz: the idle clock of every card since Volta
            if (With(gpuId, d => nvmlDeviceGetMaxClockInfo(d, 2, out a)) == null) r.MemoryMax = (int)a;
            if (With(gpuId, d => nvmlDeviceGetPowerManagementLimit(d, out a)) == null)
            {
                r.PowerNow = Watts(a);
                if (With(gpuId, d => nvmlDeviceGetPowerManagementLimitConstraints(d, out a, out b)) == null) { r.PowerMin = (int)((a + 999) / 1000); r.PowerMax = (int)(b / 1000); }
                if (With(gpuId, d => nvmlDeviceGetPowerManagementDefaultLimit(d, out a)) == null) r.PowerDefault = Watts(a);
                if (r.PowerMin == null || r.PowerDefault == null || r.PowerMax <= r.PowerMin) r.PowerNow = r.PowerMin = r.PowerMax = r.PowerDefault = null;
            }
            return r;
        }
        static int Watts(uint mw) => (int)Math.Round(mw / 1000.0);

        public string LockCore(string gpuId, int min, int max) => With(gpuId, d => nvmlDeviceSetGpuLockedClocks(d, (uint)min, (uint)max));
        public string FreeCore(string gpuId) => With(gpuId, d => nvmlDeviceResetGpuLockedClocks(d));
        public string LockMemory(string gpuId, int mhz) => With(gpuId, d => nvmlDeviceSetMemoryLockedClocks(d, (uint)mhz, (uint)mhz));
        public string FreeMemory(string gpuId) => With(gpuId, d => nvmlDeviceResetMemoryLockedClocks(d));
        public string SetPower(string gpuId, int watts) => With(gpuId, d => nvmlDeviceSetPowerManagementLimit(d, (uint)watts * 1000));

        [DllImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlInit_v2();
        [DllImport(Dll, CharSet = CharSet.Ansi), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlDeviceGetHandleByPciBusId_v2(string bus, out IntPtr dev);
        [DllImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlDeviceGetMaxClockInfo(IntPtr dev, int type, out uint mhz);
        [DllImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlDeviceGetPowerManagementLimit(IntPtr dev, out uint mw);
        [DllImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlDeviceGetPowerManagementDefaultLimit(IntPtr dev, out uint mw);
        [DllImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlDeviceGetPowerManagementLimitConstraints(IntPtr dev, out uint min, out uint max);
        [DllImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlDeviceSetGpuLockedClocks(IntPtr dev, uint min, uint max);
        [DllImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlDeviceResetGpuLockedClocks(IntPtr dev);
        [DllImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlDeviceSetMemoryLockedClocks(IntPtr dev, uint min, uint max);
        [DllImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlDeviceResetMemoryLockedClocks(IntPtr dev);
        [DllImport(Dll), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlDeviceSetPowerManagementLimit(IntPtr dev, uint mw);
    }
}
