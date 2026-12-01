using System;
using System.Collections.Generic;
using System.Linq;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Changes
{
    public class ChangeFactory
    {
        readonly IRegistry _reg;
        readonly ICommandRunner _runner;
        readonly ITaskScheduler _sched;

        public ChangeFactory(IRegistry registry, ICommandRunner runner, ITaskScheduler scheduler)
        { _reg = registry; _runner = runner; _sched = scheduler; }

        public IReadOnlyList<IChange> Create(TweakDefinition t)
        {
            var list = new List<IChange>();
            foreach (var c in t.Changes ?? new List<ChangeSpec>())
            {
                if (c.Registry != null) list.Add(new RegistryChange(c.Registry, _reg));
                else if (c.Service != null) list.Add(new ServiceChange(c.Service, _reg, _runner));
                else if (c.Task != null) list.Add(new TaskChange(c.Task, _sched));
                else if (c.Bcd != null) list.Add(new BcdChange(c.Bcd, _runner));
                else if (c.PowerScheme != null) list.Add(new PowerSchemeChange(c.PowerScheme, _runner));
                else if (c.PowerSetting != null) list.Add(new PowerSettingChange(c.PowerSetting, _runner));
                else if (c.Device != null) list.AddRange(ExpandDevice(c.Device));
                else throw new InvalidOperationException("ChangeSpec in tweak " + t.Id + " has no spec set");
            }
            return list;
        }

        const string EnumRoot = @"HKLM\SYSTEM\CurrentControlSet\Enum\";

        // Instances are read at resolve time; a device added later is simply not part of the tweak until the next resolve.
        IEnumerable<IChange> ExpandDevice(DeviceSpec d)
        {
            var rel = new List<string>();
            foreach (var dev in _reg.GetSubKeyNames(EnumRoot + d.Enumerator))
                foreach (var inst in _reg.GetSubKeyNames(EnumRoot + d.Enumerator + "\\" + dev))
                {
                    var path = d.Enumerator + "\\" + dev + "\\" + inst;
                    var svc = _reg.GetValue(EnumRoot + path, "Service") as string;
                    if (svc != null && d.Services.Any(s => string.Equals(s, svc, StringComparison.OrdinalIgnoreCase))) rel.Add(path);
                }
            rel.Sort(StringComparer.OrdinalIgnoreCase);
            return rel.Select(p => new DeviceChange(d, p, EnumRoot + p, _reg));
        }
    }
}
