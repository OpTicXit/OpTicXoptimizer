using System;
using OpTicX.Engine.Catalog;
using OpTicX.Engine.SystemAccess;

namespace OpTicX.Engine.Changes
{
    // A Windows memory feature (MMAgent): compression unless a spec names another one. Via PowerShell. Reads are never cached so the value is fresh.
    public class MemoryCompressionChange : IChange
    {
        readonly ICommandRunner _runner;
        readonly MmagentSpec _spec;

        public MemoryCompressionChange(ICommandRunner runner, MmagentSpec spec = null)
        { _runner = runner; _spec = spec ?? new MmagentSpec { Name = "MemoryCompression", Applied = "False", Default = "True" }; }

        public string Key { get { return "MMAgent|" + _spec.Name; } }
        public Scope Scope { get { return Scope.Machine; } }
        public string AppliedValue { get { return _spec.Applied; } }
        public string DefaultValue { get { return _spec.Default; } }
        public bool TargetExists() { return ReadCurrent() != null; }

        // null when MMAgent cannot be read.
        public string ReadCurrent()
        {
            var r = PowerShellCache.Run(_runner, "(Get-MMAgent)." + _spec.Name);
            var o = (r.Output ?? "").Trim();
            return r.ExitCode == 0 && (o == "True" || o == "False") ? o : null;
        }

        public void Write(string value)
        {
            string verb;
            if (value == "True") verb = "Enable";
            else if (value == "False") verb = "Disable";
            else throw new ArgumentException("Unknown " + _spec.Name + " value: " + value);
            var r = PowerShellCache.Run(_runner, verb + "-MMAgent -" + _spec.Name);
            if (r.ExitCode != 0) throw new InvalidOperationException("PowerShell failed (" + r.ExitCode + "): " + r.Output);
        }
    }
}
