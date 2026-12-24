using System;
using System.Text.RegularExpressions;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Changes
{
    // Preinstalled app: removed for the current user only (never -AllUsers, never the provisioned copy); -AllUsers is only read.
    public class AppxChange : IChange, IRemoval
    {
        public static readonly Regex Name = new Regex(@"\A[A-Za-z0-9.]+\z");
        const int NoCopyExit = 3;
        readonly AppxSpec _spec;
        readonly ICommandRunner _runner;

        public AppxChange(AppxSpec spec, ICommandRunner runner)
        {
            if (spec.Package == null || !Name.IsMatch(spec.Package)) throw new ArgumentException("Bad appx package name: " + spec.Package);
            _spec = spec; _runner = runner;
        }

        public string Key { get { return "appx:" + _spec.Package; } }
        public Scope Scope { get { return Scope.User; } }
        public string AppliedValue { get { return _spec.Applied; } }
        public bool DoneWhenMissing => _spec.Applied == "absent";
        public string DefaultValue { get { return _spec.Default; } }
        // False when no user has a copy left (nothing to restore): the row is not compatible and Revert skips it.
        public bool TargetExists()
        {
            return Listed(CurrentUserScript) || Listed("Get-AppxPackage -AllUsers | Select -Expand Name");
        }

        const string CurrentUserScript = "Get-AppxPackage | Select -Expand Name";

        bool Listed(string script)
        {
            var r = PowerShellCache.Listing(_runner, script);
            if (r.ExitCode != 0) throw new InvalidOperationException("Get-AppxPackage failed (" + r.ExitCode + "): " + r.Output);
            return PowerShellCache.Lines(r.Output).Contains(_spec.Package);
        }

        CommandResult Ps(string script) { return PowerShellCache.Run(_runner, script); }

        public string ReadCurrent() { return Listed(CurrentUserScript) ? "present" : "absent"; }

        public void Write(string value)
        {
            try { WriteCore(value); }
            finally { PowerShellCache.Clear(_runner); }
        }

        void WriteCore(string value)
        {
            CommandResult r;
            switch (value)
            {
                case "absent":
                    r = Ps("Get-AppxPackage -Name '" + _spec.Package + "' | Remove-AppxPackage");
                    break;
                case "present":
                    r = Ps("$p = Get-AppxPackage -AllUsers -Name '" + _spec.Package + "' | Select -First 1; if (-not $p) { exit " + NoCopyExit + " }; "
                        + "Add-AppxPackage -DisableDevelopmentMode -Register ($p.InstallLocation + '\\AppxManifest.xml')");
                    if (r.ExitCode == NoCopyExit) throw new InvalidOperationException("No copy of " + _spec.Package + " left on the system: reinstala la app desde Microsoft Store");
                    break;
                default: throw new ArgumentException("Unknown appx value: " + value);
            }
            if (r.ExitCode != 0) throw new InvalidOperationException("PowerShell failed (" + r.ExitCode + "): " + r.Output);
        }
    }
}
