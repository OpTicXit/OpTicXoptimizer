using System;
using System.Text.RegularExpressions;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Changes
{
    public class DefenderExclusionChange : IChange
    {
        // Absolute (drive or UNC), none of the characters that could leave the single-quoted PowerShell string.
        public static readonly Regex PathRule = new Regex(@"^(?:[A-Za-z]:\\|\\\\)[^'""`;$\r\n]+$");
        readonly DefenderExclusionSpec _spec;
        readonly ICommandRunner _runner;

        public DefenderExclusionChange(DefenderExclusionSpec spec, ICommandRunner runner)
        {
            if (spec.Path == null || !PathRule.IsMatch(spec.Path)) throw new ArgumentException("Bad Defender exclusion path: " + spec.Path);
            _spec = spec; _runner = runner;
        }

        public string Key { get { return "defender-exclusion:" + _spec.Path.ToLowerInvariant(); } }
        public Scope Scope { get { return Scope.Machine; } }
        public string AppliedValue { get { return _spec.Applied; } }
        public string DefaultValue { get { return _spec.Default; } }
        public bool TargetExists() { return true; }

        CommandResult Ps(string script)
        {
            var r = _runner.Run("powershell.exe", "-NoProfile -NonInteractive -Command \"" + script + "\"");
            if (r.ExitCode != 0) throw new InvalidOperationException("PowerShell failed (" + r.ExitCode + "): " + r.Output);
            return r;
        }

        public string ReadCurrent()
        {
            var o = Ps("(Get-MpPreference).ExclusionPath -contains '" + _spec.Path + "'").Output;
            return string.Equals((o ?? "").Trim(), "True", StringComparison.OrdinalIgnoreCase) ? "present" : "absent";
        }

        public void Write(string value)
        {
            if (value != "present" && value != "absent") throw new ArgumentException("Unknown exclusion value: " + value);
            Ps((value == "present" ? "Add" : "Remove") + "-MpPreference -ExclusionPath '" + _spec.Path + "'");
        }
    }
}
