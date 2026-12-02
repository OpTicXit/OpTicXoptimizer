using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Win32;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Changes
{
    public class ChangeFactory
    {
        readonly IRegistry _reg;
        readonly ICommandRunner _runner;
        readonly ITaskScheduler _sched;

        readonly ICommandRunner _trustedRunner;

        // trustedRunner runs services marked trusted-installer; null falls back to the normal runner.
        public ChangeFactory(IRegistry registry, ICommandRunner runner, ITaskScheduler scheduler, ICommandRunner trustedRunner = null)
        { _reg = registry; _runner = runner; _sched = scheduler; _trustedRunner = trustedRunner; }

        public IReadOnlyList<IChange> Create(TweakDefinition t)
        {
            var list = new List<IChange>();
            foreach (var c in t.Changes ?? new List<ChangeSpec>())
            {
                if (c.Registry != null) list.Add(new RegistryChange(c.Registry, _reg));
                else if (c.Service != null) list.Add(new ServiceChange(c.Service, _reg, (c.Service.TrustedInstaller && _trustedRunner != null) ? _trustedRunner : _runner));
                else if (c.Task != null) { if (!c.Task.Optional || _sched.IsEnabled(c.Task.Path) != null) list.Add(new TaskChange(c.Task, _sched)); }
                else if (c.Bcd != null) list.Add(new BcdChange(c.Bcd, _runner));
                else if (c.PowerScheme != null) list.Add(new PowerSchemeChange(c.PowerScheme, _runner));
                else if (c.PowerSetting != null) list.Add(new PowerSettingChange(c.PowerSetting, _runner));
                else if (c.Appx != null) list.Add(new AppxChange(c.Appx, _runner));
                else if (c.DefenderExclusion != null) list.Add(new DefenderExclusionChange(c.DefenderExclusion, _runner));
                else if (c.Device != null) list.AddRange(ExpandDevice(c.Device));
                else if (c.PowerAttributes != null) list.AddRange(ExpandPowerAttributes());
                else if (c.ReservedStorage != null) list.Add(new ReservedStorageChange(c.ReservedStorage, _runner));
                else if (c.PnpDevice != null) list.AddRange(ExpandPnpDevice(c.PnpDevice));
                else throw new InvalidOperationException("ChangeSpec in tweak " + t.Id + " has no spec set");
            }
            return list;
        }

        const string EnumRoot = @"HKLM\SYSTEM\CurrentControlSet\Enum\";
        const string ClassRoot = @"HKLM\SYSTEM\CurrentControlSet\Control\Class\";

        // Instances are read at resolve time; a device added later is simply not part of the tweak until the next resolve.
        static bool Unreadable(Exception e) { return e is System.Security.SecurityException || e is UnauthorizedAccessException || e is System.IO.IOException; }

        // A denied key yields no children instead of aborting the enumeration.
        IReadOnlyList<string> SafeSubKeys(string path)
        {
            try { return _reg.GetSubKeyNames(path); }
            catch (Exception e) when (Unreadable(e)) { return new string[0]; }
        }

        // Depth 2 only: DefaultPowerSchemeValues / PossibleValues live one level deeper.
        IEnumerable<IChange> ExpandPowerAttributes()
        {
            var root = PowerAttributeChange.Root.TrimEnd('\\');
            foreach (var g in SafeSubKeys(root).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                foreach (var s in SafeSubKeys(root + "\\" + g).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                {
                    // Left out when unreadable or Attributes is not a DWORD, so one odd key cannot break Detect or lose data.
                    try
                    {
                        var p = root + "\\" + g + "\\" + s;
                        if (_reg.GetValue(p, "Attributes") != null && _reg.GetValueKind(p, "Attributes") != RegistryValueKind.DWord) continue;
                    }
                    catch (Exception e) when (Unreadable(e)) { continue; }
                    yield return new PowerAttributeChange(g, s, _reg);
                }
        }

        IEnumerable<IChange> ExpandPnpDevice(PnpDeviceSpec d)
        {
            var ids = new List<string>();
            foreach (var en in SafeSubKeys(EnumRoot.TrimEnd('\\')))
                foreach (var dev in SafeSubKeys(EnumRoot + en))
                    foreach (var inst in SafeSubKeys(EnumRoot + en + "\\" + dev))
                    {
                        var path = en + "\\" + dev + "\\" + inst;
                        try
                        {
                            var hw = _reg.GetValue(EnumRoot + path, "HardwareID") as string[];
                            if (hw != null && hw.Any(h => d.HardwareIds.Any(w => h.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0))) ids.Add(path);
                        }
                        catch (Exception e) when (Unreadable(e)) { }
                    }
            ids.Sort(StringComparer.OrdinalIgnoreCase);
            return ids.Select(i => new PnpDeviceChange(i, _reg, _runner));
        }

        IEnumerable<IChange> ExpandDevice(DeviceSpec d)
        {
            var rel = new List<KeyValuePair<string, string>>();
            var want = d.Kind == "binary" ? RegistryValueKind.Binary : RegistryValueKind.DWord;
            foreach (var dev in SafeSubKeys(EnumRoot + d.Enumerator))
                foreach (var inst in SafeSubKeys(EnumRoot + d.Enumerator + "\\" + dev))
                {
                    var path = d.Enumerator + "\\" + dev + "\\" + inst;
                    try
                    {
                        var svc = _reg.GetValue(EnumRoot + path, "Service") as string;
                        if (d.ClassGuid != null)
                        { if (!string.Equals(_reg.GetValue(EnumRoot + path, "ClassGUID") as string, d.ClassGuid, StringComparison.OrdinalIgnoreCase)) continue; }
                        else if (svc == null || !d.Services.Any(s => string.Equals(s, svc, StringComparison.OrdinalIgnoreCase))) continue;
                        var bas = EnumRoot + path;
                        if (d.Target == "driver")
                        {
                            var drv = _reg.GetValue(bas, "Driver") as string;
                            if (string.IsNullOrEmpty(drv)) continue;
                            bas = ClassRoot + drv;
                        }
                        // Odd instances (wrong value type) are left out so one cannot break Detect for the rest.
                        var target = string.IsNullOrEmpty(d.Subkey) ? bas : bas + "\\" + d.Subkey;
                        if (d.OnlyIfPresent && _reg.GetValue(target, d.Name) == null) continue;
                        if (_reg.GetValue(target, d.Name) != null && _reg.GetValueKind(target, d.Name) != want) continue;
                        rel.Add(new KeyValuePair<string, string>(path, bas));
                    }
                    catch (Exception e) when (Unreadable(e)) { }
                }
            rel.Sort((x, y) => StringComparer.OrdinalIgnoreCase.Compare(x.Key, y.Key));
            return rel.Select(p => new DeviceChange(d, p.Key, p.Value, _reg));
        }
    }
}
