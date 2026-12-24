using System;
using System.Globalization;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Changes
{
    public class ServiceChange : IChange, IRemoval
    {
        readonly ServiceSpec _spec;
        readonly IRegistry _reg;
        readonly ICommandRunner _runner;

        public ServiceChange(ServiceSpec spec, IRegistry registry, ICommandRunner runner)
        { _spec = spec; _reg = registry; _runner = runner; }

        string RegPath { get { return @"HKLM\SYSTEM\CurrentControlSet\Services\" + _spec.Name; } }

        public string Key { get { return "service:" + _spec.Name; } }
        public Scope Scope { get { return Scope.Machine; } }
        public string AppliedValue { get { return _spec.Applied; } }
        public bool DoneWhenMissing => _spec.Applied == "disabled";
        public string DefaultValue { get { return _spec.Default; } }
        public bool TargetExists() { return _reg.GetValue(RegPath, "Start") != null; }

        public string ReadCurrent()
        {
            var raw = _reg.GetValue(RegPath, "Start");
            if (raw == null) throw new InvalidOperationException("Service not found: " + _spec.Name);
            switch (Convert.ToInt32(raw, CultureInfo.InvariantCulture))
            {
                case 0: return "boot";
                case 1: return "system";
                case 2: return Convert.ToInt32(_reg.GetValue(RegPath, "DelayedAutostart") ?? 0, CultureInfo.InvariantCulture) == 1 ? "delayed-auto" : "auto";
                case 3: return "manual";
                case 4: return "disabled";
                default: throw new InvalidOperationException("Unknown Start value " + raw + " for service " + _spec.Name);
            }
        }

        public void Write(string value)
        {
            // Here and not only on the page: no caller may turn off what Windows needs to start or sign in.
            if (OpTicX.Engine.Tools.ServiceRules.IsVital(_spec.Name)) throw new InvalidOperationException("Windows needs this service: " + _spec.Name);
            string x;
            switch (value)
            {
                case "boot": case "system": case "auto": case "delayed-auto": case "disabled": x = value; break;
                case "manual": x = "demand"; break;
                default: throw new ArgumentException("Unknown service start type: " + value);
            }
            var r = _runner.Run("sc.exe", "config \"" + _spec.Name + "\" start= " + x);
            if (r.ExitCode != 0) throw new InvalidOperationException("sc.exe failed (" + r.ExitCode + "): " + r.Output);
        }
    }
}
