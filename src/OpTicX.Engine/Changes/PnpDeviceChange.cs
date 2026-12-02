using System;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Changes
{
    // One present device instance, disabled/enabled with pnputil. State is read from ConfigFlags (CONFIGFLAG_DISABLED = 0x1).
    public class PnpDeviceChange : IChange
    {
        const string EnumRoot = @"HKLM\SYSTEM\CurrentControlSet\Enum\";
        readonly string _id;
        readonly IRegistry _reg;
        readonly ICommandRunner _runner;

        public PnpDeviceChange(string instanceId, IRegistry reg, ICommandRunner runner) { _id = instanceId; _reg = reg; _runner = runner; }

        public string Key { get { return "pnp:" + _id; } }
        public Scope Scope { get { return Scope.Machine; } }
        public string AppliedValue { get { return "disabled"; } }
        public string DefaultValue { get { return "enabled"; } }
        public bool TargetExists() { return true; }

        public string ReadCurrent()
        {
            var flags = _reg.GetValue(EnumRoot + _id, "ConfigFlags");
            return flags is int && ((int)flags & 1) != 0 ? "disabled" : "enabled";
        }

        public void Write(string value)
        {
            string verb;
            if (value == "disabled") verb = "/disable-device";
            else if (value == "enabled") verb = "/enable-device";
            else throw new ArgumentException("pnp-device value must be disabled or enabled, got '" + value + "'");
            var r = _runner.Run("pnputil.exe", verb + " \"" + _id + "\"");
            if (r.ExitCode != 0 && r.ExitCode != 3010) throw new InvalidOperationException("pnputil failed (" + r.ExitCode + "): " + r.Output);
        }
    }
}
