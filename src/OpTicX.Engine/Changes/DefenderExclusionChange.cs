using System;
using System.Text.RegularExpressions;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Changes
{
    public class DefenderExclusionChange : IChange
    {
        // Whitelist: drive-letter absolute path of ASCII letters, digits, space and \ - _ . ( ) only, so no quote variant (U+2018..U+201B included) can reach the script.
        public static readonly Regex PathRule = new Regex(@"\A[A-Za-z]:\\[A-Za-z0-9 \\_.()-]+\z");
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
        // Exits non-zero when Defender is not running (a third-party antivirus) or Get-MpPreference fails.
        const string ListingScript = "if ((Get-Service WinDefend -ErrorAction SilentlyContinue).Status -ne 'Running') { exit 4 }; (Get-MpPreference -ErrorAction Stop).ExclusionPath";

        // False without Defender: the row is not compatible and Revert skips it without an error.
        public bool TargetExists() { return PowerShellCache.Listing(_runner, ListingScript).ExitCode == 0; }

        CommandResult Ps(string script)
        {
            var r = PowerShellCache.Run(_runner, script);
            if (r.ExitCode != 0) throw new InvalidOperationException("PowerShell failed (" + r.ExitCode + "): " + r.Output);
            return r;
        }

        public string ReadCurrent()
        {
            var r = PowerShellCache.Listing(_runner, ListingScript);
            if (r.ExitCode != 0) throw new InvalidOperationException("PowerShell failed (" + r.ExitCode + "): " + r.Output);
            return PowerShellCache.Lines(r.Output).Contains(_spec.Path) ? "present" : "absent";
        }

        public void Write(string value)
        {
            if (value != "present" && value != "absent") throw new ArgumentException("Unknown exclusion value: " + value);
            try { Ps((value == "present" ? "Add" : "Remove") + "-MpPreference -ExclusionPath '" + _spec.Path + "'"); }
            finally { PowerShellCache.Clear(_runner); }
        }
    }
}
