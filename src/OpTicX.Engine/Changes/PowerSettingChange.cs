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

        public string Key { get { return "power-setting:" + (_spec.Scheme == null ? "" : _spec.Scheme + ":") + _spec.Subgroup + ":" + _spec.Setting + ":" + _spec.Mode; } }
        public Scope Scope { get { return Scope.Machine; } }
        public string AppliedValue { get { return _spec.Applied; } }
        public string DefaultValue { get { return _spec.Default; } }
        public bool TargetExists() { return true; }
        public bool Readable() { try { ReadCurrent(); return true; } catch (InvalidOperationException) { return false; } }

        string Powercfg(string args)
        {
            var r = _runner.Run("powercfg.exe", args);
            if (r.ExitCode != 0) throw new InvalidOperationException("powercfg " + args + " failed (" + r.ExitCode + "): " + r.Output);
            return r.Output ?? "";
        }

        // Scheme null = the active scheme; "opticx" = the fixed OpTicX scheme; "balanced" = Windows' own.
        bool Opticx
        {
            get
            {
                if (_spec.Scheme == null) return false;
                if (_spec.Scheme == "opticx") return true;
                if (_spec.Scheme == "balanced") return false;
                throw new ArgumentException("Unknown power setting scheme: " + _spec.Scheme);
            }
        }

        string Target { get { return Opticx ? PowerSchemeChange.OpticxGuid : _spec.Scheme == "balanced" ? PowerSchemeChange.BalancedGuid : "SCHEME_CURRENT"; } }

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
            var query = " " + _spec.Subgroup + " " + _spec.Setting;
            string output;
            if (Opticx && !PowerSchemeChange.OpticxExists(_runner))
            {
                // Read-only: the value the plan would start with once copied (High performance, else Balanced).
                output = Hidden(PowerSchemeChange.HighGuid + query);
                if (output == null)
                {
                    var r = _runner.Run("powercfg.exe", "/query " + PowerSchemeChange.HighGuid + query);
                    output = r.ExitCode == 0 ? r.Output ?? "" : Hidden(PowerSchemeChange.BalancedGuid + query) ?? Powercfg("/query " + PowerSchemeChange.BalancedGuid + query);
                }
            }
            else output = Hidden(Target + query) ?? Powercfg("/query " + Target + query);
            // Range settings list min/max/increment as 0x values before the AC and DC indexes.
            var hex = HexRx.Matches(output).Cast<Match>().ToArray();
            if (hex.Length < 2) throw new InvalidOperationException("No AC/DC index in powercfg output");
            var m = hex[hex.Length - (ac ? 2 : 1)].Value;
            return uint.Parse(m.Substring(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
        }

        // "/query" leaves hidden settings out (no AC/DC lines); "/qh" includes them. Null when /qh fails or shows no index.
        string Hidden(string args)
        {
            var r = _runner.Run("powercfg.exe", "/qh " + args);
            return r.ExitCode == 0 && HexRx.Matches(r.Output ?? "").Count >= 2 ? r.Output : null;
        }

        public void Write(string value)
        {
            if (Opticx) PowerSchemeChange.EnsureOpticx(_runner);
            Powercfg("/set" + (IsAc ? "ac" : "dc") + "valueindex " + Target + " " + _spec.Subgroup + " " + _spec.Setting + " " + value);
            // The value is written: a failed re-apply must not throw, or Apply's rollback would drop a valid backup.
            try
            {
                if (_spec.Scheme == null) Powercfg("/setactive SCHEME_CURRENT");
                // Re-apply only when that plan is already the active one; never switch the user's own plan.
                else if (PowerSchemeChange.ActiveGuid(_runner) == Target) Powercfg("/setactive " + Target);
            }
            catch (InvalidOperationException) { }
        }
    }
}
