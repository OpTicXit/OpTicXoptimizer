using System;
using System.Text.RegularExpressions;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Changes
{
    /// <summary>
    /// A Windows optional feature, turned off with DISM without /Remove: the files stay, so turning it back on needs no download.
    /// /English keeps the answer the same in every Windows language.
    /// </summary>
    public class OptionalFeatureChange : IChange, IRemoval
    {
        public static readonly Regex Name = new Regex(@"\A[A-Za-z0-9][A-Za-z0-9.\-]*\z");
        static readonly Regex State = new Regex(@"^\s*State\s*:\s*(.+?)\s*$", RegexOptions.Multiline);
        const int NotFound = unchecked((int)0x800F080C);
        readonly OptionalFeatureSpec _spec;
        readonly ICommandRunner _runner;
        CommandResult _info; // TargetExists and ReadCurrent are called one after the other: one DISM run serves both

        public OptionalFeatureChange(OptionalFeatureSpec spec, ICommandRunner runner)
        {
            if (spec.Name == null || !Name.IsMatch(spec.Name)) throw new ArgumentException("bad optional feature name '" + spec.Name + "'");
            _spec = spec; _runner = runner;
        }

        public string Key => "optional-feature:" + _spec.Name;
        public Scope Scope => Scope.Machine;
        public string AppliedValue => _spec.Applied;
        public bool DoneWhenMissing => _spec.Applied == "disabled";
        public string DefaultValue => _spec.Default;

        CommandResult Info() => _runner.Run("dism.exe", "/English /Online /Get-FeatureInfo /FeatureName:" + _spec.Name);

        // Not on this edition or build (Recall exists only on some PCs): the option is not offered.
        public bool TargetExists()
        {
            _info = Info();
            return _info.ExitCode != NotFound;
        }

        public string ReadCurrent()
        {
            var r = _info ?? Info();
            _info = null;
            if (r.ExitCode != 0) throw new InvalidOperationException("dism failed (" + r.ExitCode + "): " + r.Output);
            var m = State.Match(r.Output ?? "");
            if (!m.Success) throw new InvalidOperationException("cannot parse feature state: " + r.Output);
            // Enabled, Enable Pending, Disabled, Disable Pending, Disabled with Payload Removed.
            return m.Groups[1].Value.StartsWith("Disable", StringComparison.OrdinalIgnoreCase) ? "disabled" : "enabled";
        }

        public void Write(string value)
        {
            if (value != "enabled" && value != "disabled") throw new ArgumentException("bad optional-feature value '" + value + "'");
            _info = null;
            var r = _runner.Run("dism.exe", "/English /Online /" + (value == "enabled" ? "Enable" : "Disable") + "-Feature /FeatureName:" + _spec.Name + " /NoRestart");
            if (r.ExitCode != 0 && r.ExitCode != 3010) throw new InvalidOperationException("dism failed (" + r.ExitCode + "): " + r.Output);
        }
    }
}
