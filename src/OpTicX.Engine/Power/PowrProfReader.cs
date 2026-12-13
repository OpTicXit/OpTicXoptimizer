using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace OpTicX.Engine.Power
{
    // Reads every setting of the active power scheme through powrprof.dll. Read-only: no Write/Set calls are imported.
    public class PowrProfReader : IPowerSettingsReader
    {
        const uint ACCESS_SUBGROUP = 17, ACCESS_INDIVIDUAL_SETTING = 18;
        const uint ERROR_SUCCESS = 0, ERROR_MORE_DATA = 234, ERROR_NO_MORE_ITEMS = 259;
        const uint REG_DWORD = 4;
        static readonly Guid PersonalitySubgroup = new Guid("fea3413e-7e05-4911-9a71-700331f1c294");
        static readonly Guid PersonalitySetting = new Guid("245d8541-3943-4422-b025-13a784f679b7");
        static readonly Guid[] Personalities =
        {
            new Guid("a1841308-3541-4fab-bc81-f71556f20b4a"), // 0 power saver
            new Guid("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c"), // 1 high performance
            new Guid("381b4222-f694-41f0-9685-ff5bb260df2e"), // 2 balanced
        };

        [DllImport("powrprof.dll")] static extern uint PowerGetActiveScheme(IntPtr UserRootPowerKey, out IntPtr ActivePolicyGuid);
        [DllImport("powrprof.dll")] static extern uint PowerEnumerate(IntPtr RootPowerKey, IntPtr SchemeGuid, IntPtr SubGroupOfPowerSettingsGuid, uint AccessFlags, uint Index, IntPtr Buffer, ref uint BufferSize);
        [DllImport("powrprof.dll")] static extern uint PowerReadFriendlyName(IntPtr RootPowerKey, IntPtr SchemeGuid, IntPtr SubGroupOfPowerSettingsGuid, IntPtr PowerSettingGuid, IntPtr Buffer, ref uint BufferSize);
        [DllImport("powrprof.dll")] static extern uint PowerReadDescription(IntPtr RootPowerKey, IntPtr SchemeGuid, IntPtr SubGroupOfPowerSettingsGuid, IntPtr PowerSettingGuid, IntPtr Buffer, ref uint BufferSize);
        [DllImport("powrprof.dll")] static extern uint PowerReadPossibleFriendlyName(IntPtr RootPowerKey, IntPtr SubGroupOfPowerSettingsGuid, IntPtr PowerSettingGuid, uint PossibleSettingIndex, IntPtr Buffer, ref uint BufferSize);
        [DllImport("powrprof.dll")] static extern uint PowerReadPossibleValue(IntPtr RootPowerKey, IntPtr SubGroupOfPowerSettingsGuid, IntPtr PowerSettingGuid, out uint Type, uint PossibleSettingIndex, IntPtr Buffer, ref uint BufferSize);
        [DllImport("powrprof.dll")] static extern uint PowerReadValueUnitsSpecifier(IntPtr RootPowerKey, IntPtr SubGroupOfPowerSettingsGuid, IntPtr PowerSettingGuid, IntPtr Buffer, ref uint BufferSize);
        [DllImport("powrprof.dll")] static extern uint PowerReadValueMin(IntPtr RootPowerKey, IntPtr SubGroupOfPowerSettingsGuid, IntPtr PowerSettingGuid, out uint ValueMinimum);
        [DllImport("powrprof.dll")] static extern uint PowerReadValueMax(IntPtr RootPowerKey, IntPtr SubGroupOfPowerSettingsGuid, IntPtr PowerSettingGuid, out uint ValueMaximum);
        [DllImport("powrprof.dll")] static extern uint PowerReadValueIncrement(IntPtr RootPowerKey, IntPtr SubGroupOfPowerSettingsGuid, IntPtr PowerSettingGuid, out uint ValueIncrement);
        [DllImport("powrprof.dll")] static extern uint PowerReadACValueIndex(IntPtr RootPowerKey, IntPtr SchemeGuid, IntPtr SubGroupOfPowerSettingsGuid, IntPtr PowerSettingGuid, out uint AcValueIndex);
        [DllImport("powrprof.dll")] static extern uint PowerReadDCValueIndex(IntPtr RootPowerKey, IntPtr SchemeGuid, IntPtr SubGroupOfPowerSettingsGuid, IntPtr PowerSettingGuid, out uint DcValueIndex);
        [DllImport("powrprof.dll")] static extern uint PowerReadACDefaultIndex(IntPtr RootPowerKey, IntPtr SchemePersonalityGuid, IntPtr SubGroupOfPowerSettingsGuid, IntPtr PowerSettingGuid, out uint AcDefaultIndex);
        [DllImport("powrprof.dll")] static extern uint PowerReadDCDefaultIndex(IntPtr RootPowerKey, IntPtr SchemePersonalityGuid, IntPtr SubGroupOfPowerSettingsGuid, IntPtr PowerSettingGuid, out uint DcDefaultIndex);
        [DllImport("powrprof.dll")] static extern uint PowerReadSettingAttributes(IntPtr SubGroupGuid, IntPtr PowerSettingGuid);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr hMem);

        // Unmanaged copies of GUIDs, freed together.
        sealed class Pins : IDisposable
        {
            readonly List<IntPtr> _p = new List<IntPtr>();
            public IntPtr Of(Guid g)
            {
                var p = Marshal.AllocHGlobal(16);
                Marshal.StructureToPtr(g, p, false);
                _p.Add(p);
                return p;
            }
            public void Dispose() { foreach (var p in _p) Marshal.FreeHGlobal(p); }
        }

        delegate uint StringRead(IntPtr buf, ref uint size);

        // Two calls: null buffer for the size, then the read. Buffer is UTF-16.
        static string ReadString(StringRead read)
        {
            uint size = 0;
            var rc = read(IntPtr.Zero, ref size);
            if (rc != ERROR_SUCCESS && rc != ERROR_MORE_DATA) throw Fail(rc);
            if (size == 0) return "";
            var buf = Marshal.AllocHGlobal((int)size);
            try
            {
                rc = read(buf, ref size);
                if (rc != ERROR_SUCCESS) throw Fail(rc);
                return (Marshal.PtrToStringUni(buf, (int)(size / 2)) ?? "").TrimEnd('\0');
            }
            finally { Marshal.FreeHGlobal(buf); }
        }

        static Exception Fail(uint rc) { return new Win32Exception((int)rc); }

        const uint MaxItems = 256;

        static void Ok(uint rc) { if (rc != ERROR_SUCCESS) throw Fail(rc); }

        static List<Guid> Enumerate(IntPtr scheme, IntPtr sub, uint access)
        {
            var list = new List<Guid>();
            var buf = Marshal.AllocHGlobal(16);
            try
            {
                for (uint i = 0; ; i++)
                {
                    if (i >= MaxItems) throw new InvalidOperationException("more than " + MaxItems + " entries; list cut");
                    uint size = 16;
                    var rc = PowerEnumerate(IntPtr.Zero, scheme, sub, access, i, buf, ref size);
                    if (rc == ERROR_NO_MORE_ITEMS) break;
                    Ok(rc);
                    list.Add((Guid)Marshal.PtrToStructure(buf, typeof(Guid)));
                }
            }
            finally { Marshal.FreeHGlobal(buf); }
            return list;
        }

        public IReadOnlyList<PowerSettingInfo> ReadAll(out IReadOnlyList<string> errors)
        {
            var errs = new List<string>();
            var result = new List<PowerSettingInfo>();
            errors = errs;
            IntPtr active = IntPtr.Zero;
            try
            {
                var rc = PowerGetActiveScheme(IntPtr.Zero, out active);
                if (rc != ERROR_SUCCESS) { errs.Add("PowerGetActiveScheme: " + Fail(rc).Message); return result; }
                var scheme = (Guid)Marshal.PtrToStructure(active, typeof(Guid));
                using (var pins = new Pins())
                {
                    var sp = pins.Of(scheme);
                    var personality = ResolvePersonality(pins, sp, errs);
                    List<Guid> subs;
                    try { subs = Enumerate(sp, IntPtr.Zero, ACCESS_SUBGROUP); }
                    catch (Exception e) { errs.Add("enumerate subgroups: " + e.Message); return result; }
                    foreach (var sub in subs)
                    {
                        var subp = pins.Of(sub);
                        string subName = null;
                        try { subName = ReadString((IntPtr b, ref uint s) => PowerReadFriendlyName(IntPtr.Zero, IntPtr.Zero, subp, IntPtr.Zero, b, ref s)); }
                        catch (Exception e) { errs.Add("subgroup " + sub + " name: " + e.Message); }
                        List<Guid> settings;
                        try { settings = Enumerate(sp, subp, ACCESS_INDIVIDUAL_SETTING); }
                        catch (Exception e) { errs.Add("subgroup " + sub + ": " + e.Message); continue; }
                        foreach (var set in settings)
                        {
                            try { Add(result, active, ReadSetting(pins, sp, personality, subp, sub, subName, set, errs)); }
                            catch (Exception e) { errs.Add("setting " + set + ": " + e.Message); }
                        }
                    }
                }
            }
            finally { if (active != IntPtr.Zero) LocalFree(active); }
            return result;
        }

        static void Add(List<PowerSettingInfo> result, IntPtr scheme, PowerSettingInfo s)
        {
            s.Scheme = ((Guid)Marshal.PtrToStructure(scheme, typeof(Guid))).ToString();
            s.AcWindows = WindowsAc(s.SubgroupGuid, s.SettingGuid);
            result.Add(s);
        }

        /// <summary>The plugged-in value Windows ships for the Balanced plan; null when it has none. Read-only.</summary>
        public static uint? WindowsAc(string subgroup, string setting)
        {
            try
            {
                using (var pins = new Pins())
                    return PowerReadACDefaultIndex(IntPtr.Zero, pins.Of(Personalities[2]), pins.Of(new Guid(subgroup)), pins.Of(new Guid(setting)), out var v) == ERROR_SUCCESS ? v : (uint?)null;
            }
            catch (Exception) { return null; }
        }

        // Defaults need a scheme personality. Built-in plans accept their own GUID; custom plans (Ultimate, OEM,
        // duplicates) need the one named by their PERSONALITY value. IntPtr.Zero = unknown.
        static IntPtr ResolvePersonality(Pins pins, IntPtr sp, List<string> errs)
        {
            var subp = pins.Of(PersonalitySubgroup);
            var setp = pins.Of(PersonalitySetting);
            uint v;
            if (PowerReadACDefaultIndex(IntPtr.Zero, sp, subp, setp, out v) == ERROR_SUCCESS) return sp;
            var rc = PowerReadACValueIndex(IntPtr.Zero, sp, subp, setp, out v);
            if (rc == ERROR_SUCCESS && v < Personalities.Length) return pins.Of(Personalities[v]);
            errs.Add("default values unknown: cannot resolve the active scheme personality");
            return IntPtr.Zero;
        }

        static PowerSettingInfo ReadSetting(Pins pins, IntPtr sp, IntPtr personality, IntPtr subp, Guid sub, string subName, Guid set, List<string> errs)
        {
            var setp = pins.Of(set);
            var info = new PowerSettingInfo { SubgroupGuid = sub.ToString(), SubgroupName = subName, SettingGuid = set.ToString() };
            try { info.Name = ReadString((IntPtr b, ref uint s) => PowerReadFriendlyName(IntPtr.Zero, IntPtr.Zero, subp, setp, b, ref s)); }
            catch (Win32Exception) { info.Name = null; }
            if (string.IsNullOrEmpty(info.Name)) { info.Name = info.SettingGuid; errs.Add("setting " + set + ": no friendly name, using the GUID"); }
            try { info.Description = ReadString((IntPtr b, ref uint s) => PowerReadDescription(IntPtr.Zero, IntPtr.Zero, subp, setp, b, ref s)); }
            catch (Win32Exception) { info.Description = ""; } // many settings have no description
            info.Hidden = (PowerReadSettingAttributes(subp, setp) & 1) != 0;
            uint v;
            Ok(PowerReadACValueIndex(IntPtr.Zero, sp, subp, setp, out v)); info.Ac = v;
            Ok(PowerReadDCValueIndex(IntPtr.Zero, sp, subp, setp, out v)); info.Dc = v;
            if (personality != IntPtr.Zero)
            {
                if (PowerReadACDefaultIndex(IntPtr.Zero, personality, subp, setp, out v) == ERROR_SUCCESS) info.AcDefault = v;
                if (PowerReadDCDefaultIndex(IntPtr.Zero, personality, subp, setp, out v) == ERROR_SUCCESS) info.DcDefault = v;
            }

            var options = new List<PowerOption>();
            // A setting with a min and a max is a range: on build 26300 it also answers every option index without end.
            uint min, max;
            var isRange = PowerReadValueMin(IntPtr.Zero, subp, setp, out min) == ERROR_SUCCESS && PowerReadValueMax(IntPtr.Zero, subp, setp, out max) == ERROR_SUCCESS;
            var buf = Marshal.AllocHGlobal(4);
            try
            {
                for (uint i = 0; !isRange; i++)
                {
                    // Some builds answer every index with the same value: without a cap this loop never ends.
                    if (i >= MaxItems) { errs.Add("setting " + set + ": more than " + MaxItems + " options; list cut"); break; }
                    uint type, size = 4;
                    if (PowerReadPossibleValue(IntPtr.Zero, subp, setp, out type, i, buf, ref size) != ERROR_SUCCESS || type != REG_DWORD) break;
                    var value = (uint)Marshal.ReadInt32(buf);
                    string name;
                    var idx = i;
                    try { name = ReadString((IntPtr b, ref uint s) => PowerReadPossibleFriendlyName(IntPtr.Zero, subp, setp, idx, b, ref s)); }
                    catch (Win32Exception) { name = value.ToString(); }
                    // The scheme stores the option's index (powercfg "Setting Index"), not its possible value:
                    // for System cooling policy the possible value of Passive (index 0) is 1.
                    options.Add(new PowerOption { Value = i, Name = name });
                }
            }
            finally { Marshal.FreeHGlobal(buf); }
            info.Options = options;
            if (options.Count == 0)
            {
                // each part is optional: unreadable stays null
                if (PowerReadValueMin(IntPtr.Zero, subp, setp, out v) == ERROR_SUCCESS) info.Min = v;
                if (PowerReadValueMax(IntPtr.Zero, subp, setp, out v) == ERROR_SUCCESS) info.Max = v;
                if (PowerReadValueIncrement(IntPtr.Zero, subp, setp, out v) == ERROR_SUCCESS) info.Increment = v;
                try { info.Units = ReadString((IntPtr b, ref uint s) => PowerReadValueUnitsSpecifier(IntPtr.Zero, subp, setp, b, ref s)); }
                catch (Win32Exception) { info.Units = ""; }
            }
            return info;
        }
    }
}
