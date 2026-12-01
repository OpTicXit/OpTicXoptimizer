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

        public string Key { get { return "power-setting:" + (Opticx ? "opticx:" : "") + _spec.Subgroup + ":" + _spec.Setting + ":" + _spec.Mode; } }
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

        // Scheme null = the active scheme; "opticx" = the fixed OpTicX scheme.
        bool Opticx
        {
            get
            {
                if (_spec.Scheme == null) return false;
                if (_spec.Scheme == "opticx") return true;
                throw new ArgumentException("Unknown power setting scheme: " + _spec.Scheme);
            }
        }

        string Target { get { return Opticx ? PowerSchemeChange.OpticxGuid : "SCHEME_CURRENT"; } }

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
            if (Opticx && !PowerSchemeChange.OpticxExists(_runner)) return _spec.Default;
            // Range settings list min/max/increment as 0x values before the AC and DC indexes.
            var hex = HexRx.Matches(Powercfg("/query " + Target + " " + _spec.Subgroup + " " + _spec.Setting)).Cast<Match>().ToArray();
            if (hex.Length < 2) throw new InvalidOperationException("No AC/DC index in powercfg output");
            var m = hex[hex.Length - (ac ? 2 : 1)].Value;
            return uint.Parse(m.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
        }

        public void Write(string value)
        {
            if (Opticx) PowerSchemeChange.EnsureOpticx(_runner);
            Powercfg("/set" + (IsAc ? "ac" : "dc") + "valueindex " + Target + " " + _spec.Subgroup + " " + _spec.Setting + " " + value);
            if (!Opticx) Powercfg("/setactive SCHEME_CURRENT");
            // Re-apply only when OpTicX is already the active plan; never switch the user's own plan.
            else if (PowerSchemeChange.ActiveGuid(_runner) == PowerSchemeChange.OpticxGuid) Powercfg("/setactive " + PowerSchemeChange.OpticxGuid);
        }
    }
}
