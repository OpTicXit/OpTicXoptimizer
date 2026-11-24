using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Changes
{
    public class PowerSettingChange : IChange
    {
        static readonly Regex HexRx = new Regex("0x[0-9a-fA-F]{8}");
        readonly PowerSettingSpec _spec;
        readonly ICommandRunner _runner;

        public PowerSettingChange(PowerSettingSpec spec, ICommandRunner runner) { _spec = spec; _runner = runner; }

        public string Key { get { return "power-setting:" + _spec.Subgroup + ":" + _spec.Setting + ":" + _spec.Mode; } }
        public Scope Scope { get { return Scope.Machine; } }
        public string AppliedValue { get { return _spec.Applied; } }
        public string DefaultValue { get { return _spec.Default; } }
        public bool TargetExists() { return true; }

        string Powercfg(string args)
        {
            var r = _runner.Run("powercfg.exe", args);
            if (r.ExitCode != 0) throw new InvalidOperationException("powercfg " + args + " failed (" + r.ExitCode + "): " + r.Output);
            return r.Output ?? "";
        }

        bool IsAc
        {
            get
            {
                if (_spec.Mode == "ac") return true;
                if (_spec.Mode == "dc") return false;
                throw new ArgumentException("Unknown power setting mode: " + _spec.Mode);
            }
        }

        public string ReadCurrent()
        {
            var ac = IsAc;
            // Range settings list min/max/increment as 0x values before the AC and DC indexes.
            var hex = HexRx.Matches(Powercfg("/query SCHEME_CURRENT " + _spec.Subgroup + " " + _spec.Setting)).Cast<Match>().ToArray();
            if (hex.Length < 2) throw new InvalidOperationException("No AC/DC index in powercfg output");
            var m = hex[hex.Length - (ac ? 2 : 1)].Value;
            return uint.Parse(m.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
        }

        public void Write(string value)
        {
            Powercfg("/set" + (IsAc ? "ac" : "dc") + "valueindex SCHEME_CURRENT " + _spec.Subgroup + " " + _spec.Setting + " " + value);
            Powercfg("/setactive SCHEME_CURRENT");
        }
    }
}
