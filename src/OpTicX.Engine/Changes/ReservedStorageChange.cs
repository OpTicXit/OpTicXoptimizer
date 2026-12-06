using System;
using System.Text.RegularExpressions;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Changes
{
    public class ReservedStorageChange : IChange
    {
        // Matches the "state: 1 (Enabled)" shape; the state digit is locale-independent, the word is not.
        static readonly Regex State = new Regex(@":\s*([01])\b", RegexOptions.Compiled);
        static readonly Regex Word = new Regex(@"\b(?:(disabled|deshabilitado)|(enabled|habilitado))\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        readonly ReservedStorageSpec _spec;
        readonly ICommandRunner _runner;

        public ReservedStorageChange(ReservedStorageSpec spec, ICommandRunner runner) { _spec = spec; _runner = runner; }

        public string Key { get { return "reserved-storage"; } }
        public Scope Scope { get { return Scope.Machine; } }
        public string AppliedValue { get { return _spec.Applied; } }
        public string DefaultValue { get { return _spec.Default; } }
        public bool TargetExists() { return true; }

        public string ReadCurrent()
        {
            var r = _runner.Run("dism.exe", "/Online /Get-ReservedStorageState");
            if (r.ExitCode != 0) throw new InvalidOperationException("dism failed (" + r.ExitCode + "): " + r.Output);
            var m = State.Match(r.Output ?? "");
            if (m.Success) return m.Groups[1].Value == "1" ? "enabled" : "disabled";
            // Newer DISM (build 26300) writes a sentence instead: "Reserved storage is enabled."
            var w = Word.Match(r.Output ?? "");
            if (!w.Success) throw new InvalidOperationException("cannot parse reserved storage state: " + r.Output);
            return w.Groups[1].Success ? "disabled" : "enabled";
        }

        public void Write(string value)
        {
            if (value != "enabled" && value != "disabled") throw new ArgumentException("bad reserved-storage value '" + value + "'");
            var r = _runner.Run("dism.exe", "/Online /Set-ReservedStorageState /State:" + (value == "enabled" ? "Enabled" : "Disabled"));
            if (r.ExitCode != 0 && r.ExitCode != 3010) throw new InvalidOperationException("dism failed (" + r.ExitCode + "): " + r.Output);
        }
    }
}
